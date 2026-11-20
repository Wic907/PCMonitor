using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using PCMonitor.Models;
using PCMonitor.Services;

namespace PCMonitor.UI;

/// <summary>
/// Simple, lightweight Windows monitoring dashboard showing CPU temperature, GPU temperature,
/// RAM consumption, and configurable taskbar and system tray icons.
/// </summary>
public sealed class MainForm : Form, IWindowVisibilityTarget
{
    private const int DefaultRefreshIntervalMs = 1000;
    private const string PawnIoWingetId = "namazso.PawnIO";
    private const string PawnIoWebsiteUrl = "https://pawnio.eu/";

    private static readonly (string Label, Color Color)[] TextColorPresets =
    [
        ("Blanco", Color.White),
        ("Negro", Color.Black),
        ("Verde neón", Color.FromArgb(74, 222, 128)),
        ("Amarillo", Color.FromArgb(250, 204, 21)),
        ("Cian", Color.FromArgb(34, 211, 238)),
        ("Naranja", Color.FromArgb(251, 146, 60)),
        ("Rojo", Color.FromArgb(248, 113, 113))
    ];

    private static readonly (string Label, Color Color)[] BackgroundColorPresets =
    [
        ("Azul pizarra", Color.FromArgb(15, 23, 42)),
        ("Negro", Color.Black),
        ("Gris oscuro", Color.FromArgb(51, 65, 85)),
        ("Verde", Color.FromArgb(16, 137, 62)),
        ("Rojo", Color.FromArgb(185, 28, 28)),
        ("Transparente (sin fondo)", Color.Transparent)
    ];

    private const int CpuBlinkIntervalMs = 500;

    private readonly ISystemMetricsProvider _metricsProvider;
    private readonly DynamicTrayIconRenderer _gpuRamTrayRenderer;
    private readonly DynamicTrayIconRenderer _cpuTrayRenderer;
    private readonly TrayIconSettingsStore _settingsStore;
    private readonly WindowsAutostartService _autostartService;
    private readonly WindowVisibilityController _visibilityController;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly System.Windows.Forms.Timer _cpuBlinkTimer;

    private readonly MetricCardControl _cpuCard;
    private readonly MetricCardControl _gpuCard;
    private readonly MetricCardControl _ramCard;
    private readonly MetricRangeTracker _rangeTracker = new();

    private readonly CheckBox _autostartCheckBox;
    private readonly CheckBox _showTaskbarCheckBox;
    private readonly CheckBox _showTrayCheckBox;
    private readonly CheckBox _minimizeToTrayCheckBox;
    private readonly Button _hideToTrayButton;
    private readonly Button _trayMenuButton;
    private readonly ToolStripStatusLabel _statusReadingLabel;
    private readonly ToolStripStatusLabel _statusDriverLabel;
    private readonly MenuStrip _topMenuStrip;
    private readonly StatusStrip _statusStrip;

    private readonly NotifyIcon _gpuRamTrayIcon;
    private readonly NotifyIcon _cpuTrayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ToolStripMenuItem _toggleWindowMenuItem;
    private readonly ToolStripMenuItem _toggleTaskbarMenuItem;
    private readonly ToolStripMenuItem _autostartTrayMenuItem;
    private readonly ToolStripMenuItem _cpuTrayMenuItem;
    private readonly ToolStripMenuItem _gpuTrayMenuItem;
    private readonly ToolStripMenuItem _ramTrayMenuItem;
    private readonly ToolStripMenuItem _thermalBgMenuItem;
    private readonly List<(ToolStripMenuItem Item, Color Color)> _textPresetItems = [];
    private readonly List<(ToolStripMenuItem Item, Color Color)> _backgroundPresetItems = [];
    private readonly Icon? _appIcon;
    private readonly uint _taskbarCreatedMessageId = Program.RegisterWindowMessage("TaskbarCreated");
    private readonly uint _showMainWindowMessageId = Program.RegisterWindowMessage(Program.ShowMainWindowMessageName);

    private TrayIconSettings _traySettings;
    private HardwareSnapshot _lastSnapshot = HardwareSnapshot.Empty;
    private bool _isUpdatingChecks;
    private bool _cpuBlinkRedPhase;
    private bool _allowExit;
    private bool _startHiddenPending;
    private bool _monitoringStarted;

    public MainForm(ISystemMetricsProvider metricsProvider, bool startMinimizedToTray = false)
    {
        _metricsProvider = metricsProvider ?? throw new ArgumentNullException(nameof(metricsProvider));
        _gpuRamTrayRenderer = new DynamicTrayIconRenderer();
        _cpuTrayRenderer = new DynamicTrayIconRenderer();
        _settingsStore = new TrayIconSettingsStore();
        _autostartService = new WindowsAutostartService();
        _traySettings = _settingsStore.Load();
        _startHiddenPending = startMinimizedToTray;

        WindowVisibilityState? initialVisibility = startMinimizedToTray
            ? new WindowVisibilityState(
                IsWindowVisible: false,
                ShowInTaskbar: true,
                ShowTrayIcon: true,
                HideToTrayOnMinimize: true)
            : null;
        _visibilityController = new WindowVisibilityController(this, initialVisibility);

        Text = "PC Monitor";
        _appIcon = LoadAppIcon();
        if (_appIcon is not null)
        {
            Icon = _appIcon;
        }
        ClientSize = new Size(470, 588);
        MinimumSize = new Size(450, 568);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Control;
        ForeColor = Color.FromArgb(30, 41, 59);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        _topMenuStrip = BuildTopMenuStrip();
        MainMenuStrip = _topMenuStrip;

        _statusReadingLabel = new ToolStripStatusLabel("Iniciando lecturas...");
        _statusDriverLabel = new ToolStripStatusLabel("Driver CPU: comprobando...")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight
        };
        _statusStrip = new StatusStrip
        {
            SizingGrip = false,
            BackColor = SystemColors.ControlLight
        };
        _statusStrip.Items.Add(_statusReadingLabel);
        _statusStrip.Items.Add(_statusDriverLabel);

        var root = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 6),
            BackColor = SystemColors.Control
        };

        _ramCard = new MetricCardControl("Memoria física (RAM)");
        _gpuCard = new MetricCardControl("Tarjeta gráfica (GPU)");
        _cpuCard = new MetricCardControl("Procesador (CPU)");

        var controlsGroup = new GroupBox
        {
            Text = "Barra de tareas, bandeja e inicio",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            BackColor = SystemColors.Control,
            Dock = DockStyle.Top,
            Height = 176,
            Padding = new Padding(10, 4, 10, 8)
        };

        _autostartCheckBox = CreateOptionCheckBox("Ejecutar al inicio automáticamente (solo iconos en barra)", false);
        _showTaskbarCheckBox = CreateOptionCheckBox("Mostrar icono en la barra de tareas", true);
        _showTrayCheckBox = CreateOptionCheckBox("Mostrar iconos en la bandeja del sistema", true);
        _minimizeToTrayCheckBox = CreateOptionCheckBox("Ocultar a la bandeja al minimizar o cerrar", true);

        _autostartCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_isUpdatingChecks)
            {
                ApplyAutostartSetting(_autostartCheckBox.Checked);
            }
        };

        _showTaskbarCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_isUpdatingChecks)
            {
                _visibilityController.SetTaskbarIconVisible(_showTaskbarCheckBox.Checked);
            }
        };

        _showTrayCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_isUpdatingChecks)
            {
                _visibilityController.SetTrayIconVisible(_showTrayCheckBox.Checked);
            }
        };

        _minimizeToTrayCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_isUpdatingChecks)
            {
                _visibilityController.SetHideToTrayOnMinimize(_minimizeToTrayCheckBox.Checked);
            }
        };

        var actionRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 32,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 0)
        };

        _hideToTrayButton = CreateClassicButton("Ocultar a bandeja");
        _hideToTrayButton.Click += (_, _) => _visibilityController.HideWindowToTray();

        _trayMenuButton = CreateClassicButton("Configurar iconos");
        _trayMenuButton.Click += (_, _) => _trayMenu!.Show(_trayMenuButton, new Point(0, _trayMenuButton.Height));

        actionRow.Controls.Add(_hideToTrayButton);
        actionRow.Controls.Add(_trayMenuButton);

        controlsGroup.Controls.Add(actionRow);
        controlsGroup.Controls.Add(_minimizeToTrayCheckBox);
        controlsGroup.Controls.Add(_showTrayCheckBox);
        controlsGroup.Controls.Add(_showTaskbarCheckBox);
        controlsGroup.Controls.Add(_autostartCheckBox);

        // Dock=Top controls stack in reverse addition order.
        root.Controls.Add(controlsGroup);
        root.Controls.Add(_ramCard);
        root.Controls.Add(_gpuCard);
        root.Controls.Add(_cpuCard);

        // Dock=Fill must sit before Dock=Top/Bottom bars in Z-order.
        Controls.Add(root);
        Controls.Add(_statusStrip);
        Controls.Add(_topMenuStrip);

        _toggleWindowMenuItem = new ToolStripMenuItem("Ocultar ventana", null, (_, _) => _visibilityController.ToggleWindow());
        _toggleTaskbarMenuItem = new ToolStripMenuItem("Ocultar icono en barra de tareas", null, (_, _) => _visibilityController.ToggleTaskbarIcon());
        _autostartTrayMenuItem = new ToolStripMenuItem("Iniciar al arrancar (solo iconos)", null, (_, _) => ToggleAutostart());
        _cpuTrayMenuItem = CreateMetricMenuItem("Temperatura CPU (°C)", () => _traySettings.ShowCpu, v => _traySettings with { ShowCpu = v });
        _gpuTrayMenuItem = CreateMetricMenuItem("Temperatura GPU (°C)", () => _traySettings.ShowGpu, v => _traySettings with { ShowGpu = v });
        _ramTrayMenuItem = CreateMetricMenuItem("Consumo RAM (%)", () => _traySettings.ShowRam, v => _traySettings with { ShowRam = v });
        _thermalBgMenuItem = new ToolStripMenuItem("Automático según temperatura", null, (_, _) =>
            UpdateTraySettings(_traySettings with { UseThermalBackground = true }));

        _trayMenu = BuildTrayContextMenu();

        _cpuTrayIcon = CreateTrayIcon(
            "PC Monitor · CPU",
            _cpuTrayRenderer.RenderEntries(
                [_traySettings.ResolveCpuEntry(_lastSnapshot) ?? "--°"],
                _traySettings.TextColor,
                ResolveCpuBackground(_lastSnapshot)),
            _traySettings.ShouldShowCpuIcon);
        _gpuRamTrayIcon = CreateTrayIcon(
            "PC Monitor · GPU/RAM",
            _gpuRamTrayRenderer.RenderEntries(
                _traySettings.ResolveGpuRamEntries(_lastSnapshot),
                _traySettings.TextColor,
                ResolveGpuRamBackground(_lastSnapshot)),
            _traySettings.ShouldShowGpuRamIcon);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = DefaultRefreshIntervalMs };
        _refreshTimer.Tick += (_, _) => RefreshMetrics();
        _cpuBlinkTimer = new System.Windows.Forms.Timer { Interval = CpuBlinkIntervalMs };
        _cpuBlinkTimer.Tick += (_, _) => OnCpuBlinkTick();

        Resize += OnMainFormResize;
        FormClosing += OnMainFormClosing;
        Shown += (_, _) => StartMonitoringIfNeeded();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_startHiddenPending && value)
        {
            _startHiddenPending = false;
            CreateHandle();
            base.SetVisibleCore(false);
            StartMonitoringIfNeeded();
            return;
        }

        base.SetVisibleCore(value);
    }

    protected override void WndProc(ref Message m)
    {
        if (_taskbarCreatedMessageId != 0 && (uint)m.Msg == _taskbarCreatedMessageId)
        {
            ReinitializeTrayIcons();
        }
        else if (_showMainWindowMessageId != 0 && (uint)m.Msg == _showMainWindowMessageId)
        {
            _visibilityController.ShowWindow();
        }

        base.WndProc(ref m);
    }

    private void ReinitializeTrayIcons()
    {
        _cpuTrayIcon.Visible = false;
        _gpuRamTrayIcon.Visible = false;
        SyncTrayIconsVisibility(_visibilityController.State.ShowTrayIcon);
        UpdateTrayIcon(_lastSnapshot);
    }

    private void StartMonitoringIfNeeded()
    {
        if (_monitoringStarted)
        {
            return;
        }

        _monitoringStarted = true;
        if (_autostartService.IsEnabled())
        {
            _autostartService.SetEnabled(true, startMinimizedToTray: true);
        }

        SyncAutostartCheckBox();
        _visibilityController.Initialize();
        RefreshMetrics();
        _refreshTimer.Start();
    }

    public void ApplyVisibility(WindowVisibilityState state)
    {
        _isUpdatingChecks = true;
        try
        {
            _showTaskbarCheckBox.Checked = state.ShowInTaskbar;
            _showTrayCheckBox.Checked = state.ShowTrayIcon;
            _minimizeToTrayCheckBox.Checked = state.HideToTrayOnMinimize;
        }
        finally
        {
            _isUpdatingChecks = false;
        }

        SyncTrayIconsVisibility(state.ShowTrayIcon);

        if (state.IsWindowVisible)
        {
            if (!Visible)
            {
                Show();
            }

            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            if (ShowInTaskbar != state.ShowInTaskbar)
            {
                ShowInTaskbar = state.ShowInTaskbar;
            }

            Activate();
        }
        else if (Visible)
        {
            Hide();
        }

        _toggleWindowMenuItem.Text = state.IsWindowVisible ? "Ocultar ventana" : "Mostrar ventana";
        _toggleTaskbarMenuItem.Text = state.ShowInTaskbar
            ? "Ocultar icono en barra de tareas"
            : "Mostrar icono en barra de tareas";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
            _cpuBlinkTimer.Stop();
            _cpuBlinkTimer.Dispose();
            _gpuRamTrayIcon.Visible = false;
            _gpuRamTrayIcon.Dispose();
            _cpuTrayIcon.Visible = false;
            _cpuTrayIcon.Dispose();
            _trayMenu.Dispose();
            _gpuRamTrayRenderer.Dispose();
            _cpuTrayRenderer.Dispose();
            _metricsProvider.Dispose();
            _appIcon?.Dispose();
        }

        base.Dispose(disposing);
    }

    private MenuStrip BuildTopMenuStrip()
    {
        var hideItem = new ToolStripMenuItem("Ocultar a bandeja", null, (_, _) => _visibilityController.HideWindowToTray());
        var resetRangeItem = new ToolStripMenuItem("Reiniciar Mín/Máx", null, (_, _) => ResetRangeHistory());
        var installDriverItem = new ToolStripMenuItem("Instalar driver PawnIO (CPU)", null, (_, _) => InstallPawnIoDriver())
        {
            Visible = !_metricsProvider.IsCpuDriverReady
        };
        var exitItem = new ToolStripMenuItem("Salir", null, (_, _) => ExitApplication());
        var fileMenu = new ToolStripMenuItem(
            "Archivo",
            null,
            hideItem,
            resetRangeItem,
            installDriverItem,
            new ToolStripSeparator(),
            exitItem);
        fileMenu.DropDownOpening += (_, _) => installDriverItem.Visible = !_metricsProvider.IsCpuDriverReady;

        var autostartItem = new ToolStripMenuItem("Iniciar automáticamente al arrancar (solo iconos)", null, (_, _) => ToggleAutostart());
        var taskbarItem = new ToolStripMenuItem("Mostrar icono en barra de tareas", null, (_, _) => _visibilityController.ToggleTaskbarIcon());
        var trayItem = new ToolStripMenuItem("Mostrar iconos en bandeja", null, (_, _) =>
            _visibilityController.SetTrayIconVisible(!_visibilityController.State.ShowTrayIcon));
        var minimizeItem = new ToolStripMenuItem("Ocultar a bandeja al minimizar o cerrar", null, (_, _) =>
            _visibilityController.SetHideToTrayOnMinimize(!_visibilityController.State.HideToTrayOnMinimize));
        var optionsMenu = new ToolStripMenuItem("Opciones", null, autostartItem, new ToolStripSeparator(), taskbarItem, trayItem, minimizeItem);
        optionsMenu.DropDownOpening += (_, _) =>
        {
            WindowVisibilityState state = _visibilityController.State;
            autostartItem.Checked = _autostartService.IsEnabled();
            taskbarItem.Checked = state.ShowInTaskbar;
            trayItem.Checked = state.ShowTrayIcon;
            minimizeItem.Checked = state.HideToTrayOnMinimize;
        };

        var trayConfigItem = new ToolStripMenuItem("Configurar iconos de bandeja...", null, (_, _) =>
            _trayMenu.Show(_topMenuStrip, new Point(120, _topMenuStrip.Height)));
        var toolsMenu = new ToolStripMenuItem("Bandeja", null, trayConfigItem);

        var strip = new MenuStrip
        {
            BackColor = SystemColors.ControlLight,
            ForeColor = Color.FromArgb(30, 41, 59)
        };
        strip.Items.AddRange([fileMenu, optionsMenu, toolsMenu]);
        return strip;
    }

    private ContextMenuStrip BuildTrayContextMenu()
    {
        var metricsMenu = new ToolStripMenuItem("Mediciones en el icono");
        metricsMenu.DropDownItems.Add(_cpuTrayMenuItem);
        metricsMenu.DropDownItems.Add(_gpuTrayMenuItem);
        metricsMenu.DropDownItems.Add(_ramTrayMenuItem);

        var textColorMenu = BuildColorMenu(
            "Color de los números",
            TextColorPresets,
            _textPresetItems,
            color => UpdateTraySettings(_traySettings with { TextColorArgb = color.ToArgb() }),
            () => PickCustomColor(_traySettings.TextColor, c => _traySettings with { TextColorArgb = c.ToArgb() }),
            extraLeadingItem: null);

        var backgroundColorMenu = BuildColorMenu(
            "Color de fondo del icono",
            BackgroundColorPresets,
            _backgroundPresetItems,
            color => UpdateTraySettings(_traySettings with
            {
                BackgroundColorArgb = color.ToArgb(),
                UseThermalBackground = false
            }),
            () => PickCustomColor(_traySettings.BackgroundColor, c => _traySettings with
            {
                BackgroundColorArgb = c.ToArgb(),
                UseThermalBackground = false
            }),
            extraLeadingItem: _thermalBgMenuItem);

        var exitMenuItem = new ToolStripMenuItem("Salir", null, (_, _) => ExitApplication());

        var menu = new ContextMenuStrip();
        menu.Items.Add(_toggleWindowMenuItem);
        menu.Items.Add(_toggleTaskbarMenuItem);
        menu.Items.Add(_autostartTrayMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(metricsMenu);
        menu.Items.Add(textColorMenu);
        menu.Items.Add(backgroundColorMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitMenuItem);
        menu.Opening += (_, _) => SyncTrayMenuChecks();
        return menu;
    }

    private ToolStripMenuItem CreateMetricMenuItem(
        string label,
        Func<bool> getter,
        Func<bool, TrayIconSettings> updater)
    {
        var item = new ToolStripMenuItem(label) { CheckOnClick = false };
        item.Click += (_, _) => UpdateTraySettings(updater(!getter()));
        return item;
    }

    private static ToolStripMenuItem BuildColorMenu(
        string title,
        IEnumerable<(string Label, Color Color)> presets,
        List<(ToolStripMenuItem Item, Color Color)> targetRegistry,
        Action<Color> onPresetSelected,
        Action onCustomSelected,
        ToolStripMenuItem? extraLeadingItem)
    {
        var parent = new ToolStripMenuItem(title);

        if (extraLeadingItem is not null)
        {
            parent.DropDownItems.Add(extraLeadingItem);
            parent.DropDownItems.Add(new ToolStripSeparator());
        }

        foreach (var (label, color) in presets)
        {
            Color chosen = color;
            var item = new ToolStripMenuItem(label, CreateSwatchBitmap(chosen), (_, _) => onPresetSelected(chosen));
            targetRegistry.Add((item, chosen));
            parent.DropDownItems.Add(item);
        }

        parent.DropDownItems.Add(new ToolStripSeparator());
        parent.DropDownItems.Add(new ToolStripMenuItem("Elegir color personalizado...", null, (_, _) => onCustomSelected()));
        return parent;
    }

    private void SyncTrayMenuChecks()
    {
        _autostartTrayMenuItem.Checked = _autostartService.IsEnabled();
        _cpuTrayMenuItem.Checked = _traySettings.ShowCpu;
        _gpuTrayMenuItem.Checked = _traySettings.ShowGpu;
        _ramTrayMenuItem.Checked = _traySettings.ShowRam;

        foreach (var (item, color) in _textPresetItems)
        {
            item.Checked = color.ToArgb() == _traySettings.TextColorArgb;
        }

        _thermalBgMenuItem.Checked = _traySettings.UseThermalBackground;
        foreach (var (item, color) in _backgroundPresetItems)
        {
            item.Checked = !_traySettings.UseThermalBackground && color.ToArgb() == _traySettings.BackgroundColorArgb;
        }
    }

    private void ToggleAutostart() => ApplyAutostartSetting(!_autostartService.IsEnabled());

    private void ApplyAutostartSetting(bool enabled)
    {
        bool ok = _autostartService.SetEnabled(enabled, startMinimizedToTray: true);
        SyncAutostartCheckBox();
        if (!ok)
        {
            _statusReadingLabel.Text = "No se pudo actualizar el inicio automático (requiere Administrador).";
        }
    }

    private void SyncAutostartCheckBox()
    {
        _isUpdatingChecks = true;
        try
        {
            bool enabled = _autostartService.IsEnabled();
            _autostartCheckBox.Checked = enabled;
            _autostartTrayMenuItem.Checked = enabled;
        }
        finally
        {
            _isUpdatingChecks = false;
        }
    }

    private void UpdateTraySettings(TrayIconSettings updated)
    {
        _traySettings = updated;
        _settingsStore.Save(_traySettings);
        SyncTrayIconsVisibility(_visibilityController.State.ShowTrayIcon);
        UpdateTrayIcon(_lastSnapshot);
    }

    private void PickCustomColor(Color initialColor, Func<Color, TrayIconSettings> updater)
    {
        using var dialog = new ColorDialog
        {
            AllowFullOpen = true,
            FullOpen = true,
            AnyColor = true,
            Color = initialColor.A == 0 ? Color.FromArgb(15, 23, 42) : initialColor
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            UpdateTraySettings(updater(dialog.Color));
        }
    }

    private void RefreshMetrics()
    {
        try
        {
            HardwareSnapshot snapshot = _metricsProvider.ReadSnapshot();
            _lastSnapshot = snapshot;
            _rangeTracker.Record(snapshot);
            RenderSnapshot(snapshot);
        }
        catch (Exception ex)
        {
            _statusReadingLabel.Text = $"Error leyendo sensores: {ex.Message}";
        }
    }

    private void ResetRangeHistory()
    {
        _rangeTracker.Reset();
        _rangeTracker.Record(_lastSnapshot);
        RenderSnapshot(_lastSnapshot);
    }

    private void RenderSnapshot(HardwareSnapshot snapshot)
    {
        double cpuFill = snapshot.CpuTemperatureC ?? 0.0;
        string cpuDetail = snapshot.CpuDiagnostic ?? $"Estado térmico: {FormatLevelLabel(snapshot.CpuLevel)}";
        string cpuRange = FormatTemperatureRange(_rangeTracker.CpuMinC, _rangeTracker.CpuMaxC);
        _cpuCard.UpdateMetric(
            snapshot.CpuName,
            HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC),
            cpuRange,
            cpuFill,
            snapshot.CpuLevel,
            cpuDetail);

        double gpuFill = snapshot.GpuTemperatureC ?? 0.0;
        string gpuDetail = snapshot.GpuDiagnostic ?? $"Estado térmico: {FormatLevelLabel(snapshot.GpuLevel)}";
        string gpuRange = FormatTemperatureRange(_rangeTracker.GpuMinC, _rangeTracker.GpuMaxC);
        _gpuCard.UpdateMetric(
            snapshot.GpuName,
            HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC),
            gpuRange,
            gpuFill,
            snapshot.GpuLevel,
            gpuDetail);

        string ramValue = string.Create(CultureInfo.InvariantCulture, $"{snapshot.Memory.UsedPercent:0.0}%");
        string ramRange = FormatPercentRange(_rangeTracker.RamMinPercent, _rangeTracker.RamMaxPercent);
        string ramDetail = string.Create(
            CultureInfo.InvariantCulture,
            $"{snapshot.Memory.UsedGigabytes:0.0} GB / {snapshot.Memory.TotalGigabytes:0.0} GB en uso");
        _ramCard.UpdateMetric(
            "Memoria física del sistema",
            ramValue,
            ramRange,
            snapshot.Memory.UsedPercent,
            snapshot.Memory.Level,
            ramDetail);

        _statusReadingLabel.Text = $"Última lectura: {snapshot.CapturedAt:HH:mm:ss} · 1 s";
        _statusDriverLabel.Text = _metricsProvider.IsCpuDriverReady
            ? (_metricsProvider.IsElevated ? "PawnIO: OK (Admin)" : "PawnIO: Instalado")
            : "PawnIO: No instalado";

        UpdateTrayIcon(snapshot);
    }

    private void UpdateTrayIcon(HardwareSnapshot snapshot)
    {
        IReadOnlyList<string> gpuRamEntries = _traySettings.ResolveGpuRamEntries(snapshot);
        if (gpuRamEntries.Count > 0)
        {
            _gpuRamTrayIcon.Icon = _gpuRamTrayRenderer.RenderEntries(
                gpuRamEntries,
                _traySettings.TextColor,
                ResolveGpuRamBackground(snapshot));
        }

        string gpuRamTooltip = $"GPU: {HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC)} | " +
                               $"RAM: {snapshot.Memory.UsedPercent:0.0}% ({snapshot.Memory.UsedGigabytes:0.0}/{snapshot.Memory.TotalGigabytes:0.0} GB)";
        _gpuRamTrayIcon.Text = TruncateTooltip(gpuRamTooltip);

        SyncCpuBlinkTimer(snapshot);
        RenderCpuTrayIcon(snapshot);

        string cpuTooltip = $"CPU: {HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC)}";
        _cpuTrayIcon.Text = TruncateTooltip(cpuTooltip);
    }

    private void SyncCpuBlinkTimer(HardwareSnapshot snapshot)
    {
        bool shouldBlink = _traySettings.ShowCpu && TrayIconSettings.IsCpuTemperatureAlert(snapshot.CpuTemperatureC);
        if (shouldBlink)
        {
            if (!_cpuBlinkTimer.Enabled)
            {
                _cpuBlinkRedPhase = true;
                _cpuBlinkTimer.Start();
            }
        }
        else
        {
            if (_cpuBlinkTimer.Enabled)
            {
                _cpuBlinkTimer.Stop();
            }

            _cpuBlinkRedPhase = false;
        }
    }

    private void OnCpuBlinkTick()
    {
        if (!_traySettings.ShowCpu || !TrayIconSettings.IsCpuTemperatureAlert(_lastSnapshot.CpuTemperatureC))
        {
            _cpuBlinkTimer.Stop();
            _cpuBlinkRedPhase = false;
            RenderCpuTrayIcon(_lastSnapshot);
            return;
        }

        _cpuBlinkRedPhase = !_cpuBlinkRedPhase;
        RenderCpuTrayIcon(_lastSnapshot);
    }

    private void RenderCpuTrayIcon(HardwareSnapshot snapshot)
    {
        string? cpuEntry = _traySettings.ResolveCpuEntry(snapshot);
        if (cpuEntry is null)
        {
            return;
        }

        Color textColor = _traySettings.ResolveCpuTextColor(snapshot.CpuTemperatureC, _cpuBlinkRedPhase);
        _cpuTrayIcon.Icon = _cpuTrayRenderer.RenderEntries(
            [cpuEntry],
            textColor,
            ResolveCpuBackground(snapshot));
    }

    private NotifyIcon CreateTrayIcon(string initialText, Icon initialIcon, bool visible)
    {
        var icon = new NotifyIcon
        {
            Text = TruncateTooltip(initialText),
            ContextMenuStrip = _trayMenu,
            Icon = initialIcon,
            Visible = visible
        };
        icon.DoubleClick += (_, _) => _visibilityController.ToggleWindow();
        return icon;
    }

    private void SyncTrayIconsVisibility(bool showTrayIcons)
    {
        _gpuRamTrayIcon.Visible = showTrayIcons && _traySettings.ShouldShowGpuRamIcon;
        _cpuTrayIcon.Visible = showTrayIcons && _traySettings.ShouldShowCpuIcon;
    }

    private Color ResolveGpuRamBackground(HardwareSnapshot snapshot)
    {
        if (!_traySettings.UseThermalBackground)
        {
            return _traySettings.BackgroundColor;
        }

        MetricLevel gpuLevel = _traySettings.ShowGpu ? snapshot.GpuLevel : MetricLevel.Normal;
        MetricLevel ramLevel = _traySettings.ShowRam ? snapshot.Memory.Level : MetricLevel.Normal;
        MetricLevel highest = (MetricLevel)Math.Max((int)gpuLevel, (int)ramLevel);
        return DynamicTrayIconRenderer.ResolveLevelColor(highest);
    }

    private Color ResolveCpuBackground(HardwareSnapshot snapshot)
    {
        return _traySettings.UseThermalBackground
            ? DynamicTrayIconRenderer.ResolveLevelColor(snapshot.CpuLevel)
            : _traySettings.BackgroundColor;
    }

    // NotifyIcon.Text is limited to 63 characters on Windows.
    private static string TruncateTooltip(string text) => text.Length <= 63 ? text : text[..63];

    private void OnMainFormResize(object? sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized && _visibilityController.State.HideToTrayOnMinimize)
        {
            _visibilityController.HideWindowToTray();
        }
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_allowExit || e.CloseReason == CloseReason.WindowsShutDown)
        {
            return;
        }

        if (_visibilityController.State.HideToTrayOnMinimize)
        {
            e.Cancel = true;
            _visibilityController.HideWindowToTray();
        }
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
        Application.Exit();
    }

    private void InstallPawnIoDriver()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "winget",
                Arguments = $"install --id {PawnIoWingetId} --exact --accept-package-agreements --accept-source-agreements",
                UseShellExecute = true
            });
            _statusReadingLabel.Text = "Instalando PawnIO... Al finalizar, reinicia PC Monitor.";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = PawnIoWebsiteUrl,
                UseShellExecute = true
            });
        }
    }

    private static Icon? LoadAppIcon()
    {
        using Stream? stream = typeof(MainForm).Assembly.GetManifestResourceStream("PCMonitor.Assets.pc-monitor.ico");
        return stream is null ? null : new Icon(stream);
    }

    private static Bitmap CreateSwatchBitmap(Color color)
    {
        var bmp = new Bitmap(14, 14);
        using Graphics g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        if (color.A > 0)
        {
            using var brush = new SolidBrush(color);
            g.FillRectangle(brush, 1, 1, 12, 12);
        }

        using var pen = new Pen(Color.Gray);
        g.DrawRectangle(pen, 1, 1, 11, 11);
        return bmp;
    }

    private static Button CreateClassicButton(string text) => new()
    {
        Text = text,
        AutoSize = true,
        FlatStyle = FlatStyle.System,
        Cursor = Cursors.Hand,
        Padding = new Padding(4, 1, 4, 1)
    };

    private static CheckBox CreateOptionCheckBox(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        Dock = DockStyle.Top,
        Height = 26,
        ForeColor = Color.FromArgb(30, 41, 59),
        Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
        AutoEllipsis = true
    };

    private static string FormatTemperatureRange(double? minC, double? maxC)
    {
        string minText = HardwareSnapshot.FormatTemperature(minC);
        string maxText = HardwareSnapshot.FormatTemperature(maxC);
        return $"Mín: {minText}   Máx: {maxText}";
    }

    private static string FormatPercentRange(double? minPercent, double? maxPercent)
    {
        string minText = minPercent is null ? "--%" : string.Create(CultureInfo.InvariantCulture, $"{minPercent.Value:0.0}%");
        string maxText = maxPercent is null ? "--%" : string.Create(CultureInfo.InvariantCulture, $"{maxPercent.Value:0.0}%");
        return $"Mín: {minText}   Máx: {maxText}";
    }

    private static string FormatLevelLabel(MetricLevel level) => level switch
    {
        MetricLevel.Normal => "Normal",
        MetricLevel.Warm => "Templado",
        MetricLevel.Hot => "Alto",
        _ => "No disponible"
    };
}
