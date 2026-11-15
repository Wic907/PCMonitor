using System.Diagnostics;
using System.Drawing;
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

    private readonly ISystemMetricsProvider _metricsProvider;
    private readonly DynamicTrayIconRenderer _tempTrayRenderer;
    private readonly DynamicTrayIconRenderer _ramTrayRenderer;
    private readonly TrayIconSettingsStore _settingsStore;
    private readonly WindowVisibilityController _visibilityController;
    private readonly System.Windows.Forms.Timer _refreshTimer;

    private readonly MetricCardControl _cpuCard;
    private readonly MetricCardControl _gpuCard;
    private readonly MetricCardControl _ramCard;

    private readonly CheckBox _showTaskbarCheckBox;
    private readonly CheckBox _showTrayCheckBox;
    private readonly CheckBox _minimizeToTrayCheckBox;
    private readonly Button _hideToTrayButton;
    private readonly Button _trayMenuButton;
    private readonly Button _cpuActionButton;
    private readonly Label _footerLabel;

    private readonly NotifyIcon _tempTrayIcon;
    private readonly NotifyIcon _ramTrayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ToolStripMenuItem _toggleWindowMenuItem;
    private readonly ToolStripMenuItem _toggleTaskbarMenuItem;
    private readonly ToolStripMenuItem _cpuTrayMenuItem;
    private readonly ToolStripMenuItem _gpuTrayMenuItem;
    private readonly ToolStripMenuItem _ramTrayMenuItem;
    private readonly ToolStripMenuItem _thermalBgMenuItem;
    private readonly List<(ToolStripMenuItem Item, Color Color)> _textPresetItems = [];
    private readonly List<(ToolStripMenuItem Item, Color Color)> _backgroundPresetItems = [];

    private TrayIconSettings _traySettings;
    private HardwareSnapshot _lastSnapshot = HardwareSnapshot.Empty;
    private bool _isUpdatingChecks;
    private bool _allowExit;

    public MainForm(ISystemMetricsProvider metricsProvider)
    {
        _metricsProvider = metricsProvider ?? throw new ArgumentNullException(nameof(metricsProvider));
        _tempTrayRenderer = new DynamicTrayIconRenderer();
        _ramTrayRenderer = new DynamicTrayIconRenderer();
        _settingsStore = new TrayIconSettingsStore();
        _traySettings = _settingsStore.Load();
        _visibilityController = new WindowVisibilityController(this);

        Text = "PC Monitor";
        ClientSize = new Size(470, 565);
        MinimumSize = new Size(440, 545);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.White;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        var root = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16)
        };

        var titleLabel = new Label
        {
            Text = "Monitor de PC",
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.White,
            Dock = DockStyle.Top,
            Height = 32
        };

        var subtitleLabel = new Label
        {
            Text = "Temperaturas en tiempo real, RAM e icono configurable en bandeja",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(148, 163, 184),
            Dock = DockStyle.Top,
            Height = 24
        };

        _ramCard = new MetricCardControl("Memoria RAM");
        _gpuCard = new MetricCardControl("Temperatura GPU");
        _cpuCard = new MetricCardControl("Temperatura CPU");

        var controlsPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 152,
            BackColor = Color.FromArgb(30, 41, 59),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(12, 8, 12, 8)
        };

        _showTaskbarCheckBox = CreateOptionCheckBox("Mostrar icono en la barra de tareas", true);
        _showTrayCheckBox = CreateOptionCheckBox("Mostrar icono en la bandeja del sistema", true);
        _minimizeToTrayCheckBox = CreateOptionCheckBox("Ocultar a la bandeja al minimizar o cerrar", true);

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
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        _hideToTrayButton = CreateActionButton("Ocultar a bandeja", Color.FromArgb(51, 65, 85), Color.FromArgb(71, 85, 105));
        _hideToTrayButton.Click += (_, _) => _visibilityController.HideWindowToTray();

        _trayMenuButton = CreateActionButton("Configurar icono", Color.FromArgb(51, 65, 85), Color.FromArgb(71, 85, 105));
        _trayMenuButton.Click += (_, _) => _trayMenu!.Show(_trayMenuButton, new Point(0, _trayMenuButton.Height));

        _cpuActionButton = CreateActionButton("Instalar PawnIO (CPU)", Color.FromArgb(180, 83, 9), Color.FromArgb(217, 119, 6));
        _cpuActionButton.Visible = false;
        _cpuActionButton.Click += (_, _) => HandleCpuAction();

        actionRow.Controls.Add(_hideToTrayButton);
        actionRow.Controls.Add(_trayMenuButton);
        actionRow.Controls.Add(_cpuActionButton);

        controlsPanel.Controls.Add(actionRow);
        controlsPanel.Controls.Add(_minimizeToTrayCheckBox);
        controlsPanel.Controls.Add(_showTrayCheckBox);
        controlsPanel.Controls.Add(_showTaskbarCheckBox);

        _footerLabel = new Label
        {
            Text = "Iniciando lecturas...",
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Dock=Top controls stack in reverse addition order.
        root.Controls.Add(controlsPanel);
        root.Controls.Add(_ramCard);
        root.Controls.Add(_gpuCard);
        root.Controls.Add(_cpuCard);
        root.Controls.Add(subtitleLabel);
        root.Controls.Add(titleLabel);
        root.Controls.Add(_footerLabel);

        Controls.Add(root);

        _toggleWindowMenuItem = new ToolStripMenuItem("Ocultar ventana", null, (_, _) => _visibilityController.ToggleWindow());
        _toggleTaskbarMenuItem = new ToolStripMenuItem("Ocultar icono en barra de tareas", null, (_, _) => _visibilityController.ToggleTaskbarIcon());
        _cpuTrayMenuItem = CreateMetricMenuItem("Temperatura CPU (°C)", () => _traySettings.ShowCpu, v => _traySettings with { ShowCpu = v });
        _gpuTrayMenuItem = CreateMetricMenuItem("Temperatura GPU (°C)", () => _traySettings.ShowGpu, v => _traySettings with { ShowGpu = v });
        _ramTrayMenuItem = CreateMetricMenuItem("Consumo RAM (%)", () => _traySettings.ShowRam, v => _traySettings with { ShowRam = v });
        _thermalBgMenuItem = new ToolStripMenuItem("Automático según temperatura", null, (_, _) =>
            UpdateTraySettings(_traySettings with { UseThermalBackground = true }));

        _trayMenu = BuildTrayContextMenu();

        _ramTrayIcon = CreateTrayIcon(
            "PC Monitor · RAM",
            _ramTrayRenderer.RenderEntries([_traySettings.ResolveRamEntry(_lastSnapshot) ?? "--%"], _traySettings.TextColor, ResolveRamBackground(_lastSnapshot)),
            _traySettings.ShouldShowRamIcon);
        _tempTrayIcon = CreateTrayIcon(
            "PC Monitor · CPU/GPU",
            _tempTrayRenderer.RenderEntries(_traySettings.ResolveTemperatureEntries(_lastSnapshot), _traySettings.TextColor, ResolveTemperatureBackground(_lastSnapshot)),
            _traySettings.ShouldShowTemperatureIcon);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = DefaultRefreshIntervalMs };
        _refreshTimer.Tick += (_, _) => RefreshMetrics();

        Resize += OnMainFormResize;
        FormClosing += OnMainFormClosing;
        Shown += (_, _) =>
        {
            _visibilityController.Initialize();
            RefreshMetrics();
            _refreshTimer.Start();
        };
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

        if (ShowInTaskbar != state.ShowInTaskbar)
        {
            ShowInTaskbar = state.ShowInTaskbar;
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
            _tempTrayIcon.Visible = false;
            _tempTrayIcon.Dispose();
            _ramTrayIcon.Visible = false;
            _ramTrayIcon.Dispose();
            _trayMenu.Dispose();
            _tempTrayRenderer.Dispose();
            _ramTrayRenderer.Dispose();
            _metricsProvider.Dispose();
        }

        base.Dispose(disposing);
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
            RenderSnapshot(snapshot);
        }
        catch (Exception ex)
        {
            _footerLabel.Text = $"Error leyendo sensores: {ex.Message}";
        }
    }

    private void RenderSnapshot(HardwareSnapshot snapshot)
    {
        double cpuFill = snapshot.CpuTemperatureC ?? 0.0;
        string cpuDetail = snapshot.CpuDiagnostic ?? $"Estado térmico: {FormatLevelLabel(snapshot.CpuLevel)}";
        _cpuCard.UpdateMetric(
            snapshot.CpuName,
            HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC),
            cpuFill,
            snapshot.CpuLevel,
            cpuDetail);

        double gpuFill = snapshot.GpuTemperatureC ?? 0.0;
        string gpuDetail = snapshot.GpuDiagnostic ?? $"Estado térmico: {FormatLevelLabel(snapshot.GpuLevel)}";
        _gpuCard.UpdateMetric(
            snapshot.GpuName,
            HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC),
            gpuFill,
            snapshot.GpuLevel,
            gpuDetail);

        string ramValue = $"{snapshot.Memory.UsedPercent:0.0}%";
        string ramDetail = $"{snapshot.Memory.UsedGigabytes:0.0} GB / {snapshot.Memory.TotalGigabytes:0.0} GB en uso";
        _ramCard.UpdateMetric(
            "Memoria física del sistema",
            ramValue,
            snapshot.Memory.UsedPercent,
            snapshot.Memory.Level,
            ramDetail);

        UpdateCpuActionButton(snapshot);
        _footerLabel.Text = $"Última lectura: {snapshot.CapturedAt:HH:mm:ss} · Intervalo: 1 s";

        UpdateTrayIcon(snapshot);
    }

    private void UpdateCpuActionButton(HardwareSnapshot snapshot)
    {
        if (snapshot.CpuTemperatureC is not null)
        {
            _cpuActionButton.Visible = false;
            return;
        }

        if (!_metricsProvider.IsCpuDriverReady)
        {
            _cpuActionButton.Text = "Instalar PawnIO (CPU)";
            _cpuActionButton.Visible = true;
            return;
        }

        if (!_metricsProvider.IsElevated)
        {
            _cpuActionButton.Text = "Reiniciar como Admin (CPU)";
            _cpuActionButton.Visible = true;
            return;
        }

        _cpuActionButton.Visible = false;
    }

    private void UpdateTrayIcon(HardwareSnapshot snapshot)
    {
        IReadOnlyList<string> tempEntries = _traySettings.ResolveTemperatureEntries(snapshot);
        if (tempEntries.Count > 0)
        {
            _tempTrayIcon.Icon = _tempTrayRenderer.RenderEntries(
                tempEntries,
                _traySettings.TextColor,
                ResolveTemperatureBackground(snapshot));
        }

        string tempTooltip = $"CPU: {HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC)} | " +
                             $"GPU: {HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC)}";
        _tempTrayIcon.Text = TruncateTooltip(tempTooltip);

        string? ramEntry = _traySettings.ResolveRamEntry(snapshot);
        if (ramEntry is not null)
        {
            _ramTrayIcon.Icon = _ramTrayRenderer.RenderEntries(
                [ramEntry],
                _traySettings.TextColor,
                ResolveRamBackground(snapshot));
        }

        string ramTooltip = $"RAM: {snapshot.Memory.UsedPercent:0.0}% ({snapshot.Memory.UsedGigabytes:0.0}/{snapshot.Memory.TotalGigabytes:0.0} GB)";
        _ramTrayIcon.Text = TruncateTooltip(ramTooltip);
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
        _tempTrayIcon.Visible = showTrayIcons && _traySettings.ShouldShowTemperatureIcon;
        _ramTrayIcon.Visible = showTrayIcons && _traySettings.ShouldShowRamIcon;
    }

    private Color ResolveTemperatureBackground(HardwareSnapshot snapshot)
    {
        if (!_traySettings.UseThermalBackground)
        {
            return _traySettings.BackgroundColor;
        }

        MetricLevel highestThermal = (MetricLevel)Math.Max((int)snapshot.CpuLevel, (int)snapshot.GpuLevel);
        return DynamicTrayIconRenderer.ResolveLevelColor(highestThermal);
    }

    private Color ResolveRamBackground(HardwareSnapshot snapshot)
    {
        return _traySettings.UseThermalBackground
            ? DynamicTrayIconRenderer.ResolveLevelColor(snapshot.Memory.Level)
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

    private void HandleCpuAction()
    {
        if (!_metricsProvider.IsCpuDriverReady)
        {
            InstallPawnIoDriver();
            return;
        }

        RestartAsAdministrator();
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
            _footerLabel.Text = "Instalando PawnIO... Al finalizar, reinicia PC Monitor.";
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

    private void RestartAsAdministrator()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            ExitApplication();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"No se pudo reiniciar con permisos de administrador: {ex.Message}",
                "PC Monitor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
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

    private static Button CreateActionButton(string text, Color backColor, Color borderColor)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Padding = new Padding(6, 2, 6, 2)
        };
        button.FlatAppearance.BorderColor = borderColor;
        return button;
    }

    private static CheckBox CreateOptionCheckBox(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        Dock = DockStyle.Top,
        Height = 28,
        ForeColor = Color.FromArgb(226, 232, 240),
        Font = new Font("Segoe UI", 9f),
        AutoEllipsis = true
    };

    private static string FormatLevelLabel(MetricLevel level) => level switch
    {
        MetricLevel.Normal => "Normal",
        MetricLevel.Warm => "Templado",
        MetricLevel.Hot => "Alto",
        _ => "No disponible"
    };
}
