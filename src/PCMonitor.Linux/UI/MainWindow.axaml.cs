using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using PCMonitor.Models;
using PCMonitor.Services;
using DrawingColor = System.Drawing.Color;

namespace PCMonitor.UI;

public sealed partial class MainWindow : Window
{
    private const int RefreshIntervalMs = 1000;
    private const int CpuBlinkIntervalMs = 500;

    private static readonly (string Label, DrawingColor Color)[] TextColorPresets =
    [
        ("Blanco", DrawingColor.White),
        ("Negro", DrawingColor.Black),
        ("Verde neón", DrawingColor.FromArgb(74, 222, 128)),
        ("Amarillo", DrawingColor.FromArgb(250, 204, 21)),
        ("Cian", DrawingColor.FromArgb(34, 211, 238)),
        ("Naranja", DrawingColor.FromArgb(251, 146, 60)),
        ("Rojo", DrawingColor.FromArgb(248, 113, 113))
    ];

    private static readonly (string Label, DrawingColor Color)[] BackgroundColorPresets =
    [
        ("Azul pizarra", DrawingColor.FromArgb(15, 23, 42)),
        ("Negro", DrawingColor.Black),
        ("Gris oscuro", DrawingColor.FromArgb(51, 65, 85)),
        ("Verde", DrawingColor.FromArgb(16, 137, 62)),
        ("Rojo", DrawingColor.FromArgb(185, 28, 28)),
        ("Transparente (sin fondo)", DrawingColor.Transparent)
    ];

    private readonly ISystemMetricsProvider _metricsProvider;
    private readonly Action _shutdownAction;
    private readonly TrayIconSettingsStore _settingsStore = new();
    private readonly LinuxAutostartService _autostartService = new();
    private readonly MetricRangeTracker _rangeTracker = new();
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _cpuBlinkTimer;

    private readonly TrayIcon _cpuTrayIcon;
    private readonly TrayIcon _gpuRamTrayIcon;
    private readonly NativeMenuItem _trayToggleWindowItem;
    private readonly NativeMenuItem _trayAutostartItem;
    private readonly NativeMenuItem _trayCpuMetricItem;
    private readonly NativeMenuItem _trayGpuMetricItem;
    private readonly NativeMenuItem _trayRamMetricItem;
    private readonly NativeMenuItem _trayThermalBgItem;
    private readonly List<(MenuItem Item, DrawingColor Color)> _menuTextPresetItems = [];
    private readonly List<(MenuItem Item, DrawingColor Color)> _menuBgPresetItems = [];
    private MenuItem? _menuThermalBgItem;

    private TrayIconSettings _traySettings;
    private HardwareSnapshot _lastSnapshot = HardwareSnapshot.Empty;
    private bool _showTrayIcons = true;
    private bool _minimizeToTray = true;
    private bool _isUpdatingChecks;
    private bool _cpuBlinkRedPhase;
    private bool _allowExit;

    public MainWindow(
        ISystemMetricsProvider metricsProvider,
        Action shutdownAction,
        bool startMinimizedToTray = false)
    {
        _metricsProvider = metricsProvider ?? throw new ArgumentNullException(nameof(metricsProvider));
        _shutdownAction = shutdownAction ?? throw new ArgumentNullException(nameof(shutdownAction));
        _traySettings = _settingsStore.Load();

        InitializeComponent();
        LoadWindowIcon();
        BuildColorSubmenus();

        if (startMinimizedToTray)
        {
            ShowInTaskbar = false;
            _showTrayIcons = true;
        }

        _trayToggleWindowItem = new NativeMenuItem(startMinimizedToTray ? "Mostrar ventana" : "Ocultar ventana");
        _trayToggleWindowItem.Click += (_, _) => ToggleWindowVisibility();

        _trayAutostartItem = new NativeMenuItem("Iniciar al arrancar (solo iconos)")
        {
            ToggleType = NativeMenuItemToggleType.CheckBox
        };
        _trayAutostartItem.Click += (_, _) => ToggleAutostart();

        _trayCpuMetricItem = new NativeMenuItem("Temperatura CPU (°C)") { ToggleType = NativeMenuItemToggleType.CheckBox };
        _trayCpuMetricItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowCpu = !_traySettings.ShowCpu });

        _trayGpuMetricItem = new NativeMenuItem("Temperatura GPU (°C)") { ToggleType = NativeMenuItemToggleType.CheckBox };
        _trayGpuMetricItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowGpu = !_traySettings.ShowGpu });

        _trayRamMetricItem = new NativeMenuItem("Consumo RAM (%)") { ToggleType = NativeMenuItemToggleType.CheckBox };
        _trayRamMetricItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowRam = !_traySettings.ShowRam });

        _trayThermalBgItem = new NativeMenuItem("Fondo automático térmico") { ToggleType = NativeMenuItemToggleType.CheckBox };
        _trayThermalBgItem.Click += (_, _) => UpdateTraySettings(_traySettings with { UseThermalBackground = !_traySettings.UseThermalBackground });

        NativeMenu trayMenu = BuildTrayNativeMenu();

        _cpuTrayIcon = new TrayIcon
        {
            ToolTipText = "PC Monitor · CPU",
            Menu = trayMenu,
            IsVisible = _showTrayIcons && _traySettings.ShouldShowCpuIcon
        };
        _cpuTrayIcon.Clicked += (_, _) => ToggleWindowVisibility();

        _gpuRamTrayIcon = new TrayIcon
        {
            ToolTipText = "PC Monitor · GPU/RAM",
            Menu = trayMenu,
            IsVisible = _showTrayIcons && _traySettings.ShouldShowGpuRamIcon
        };
        _gpuRamTrayIcon.Clicked += (_, _) => ToggleWindowVisibility();

        if (Application.Current is not null)
        {
            TrayIcon.SetIcons(Application.Current, [_cpuTrayIcon, _gpuRamTrayIcon]);
        }

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RefreshIntervalMs) };
        _refreshTimer.Tick += (_, _) => RefreshMetrics();

        _cpuBlinkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(CpuBlinkIntervalMs) };
        _cpuBlinkTimer.Tick += (_, _) => OnCpuBlinkTick();

        Closing += OnWindowClosing;
        PropertyChanged += (_, args) =>
        {
            if (args.Property == WindowStateProperty && WindowState == WindowState.Minimized && _minimizeToTray)
            {
                HideToTray();
            }
        };

        SyncOptionChecks();
        RefreshMetrics();
        _refreshTimer.Start();
    }

    private void LoadWindowIcon()
    {
        try
        {
            var uri = new Uri("avares://PCMonitor/Assets/pc-monitor.ico");
            if (AssetLoader.Exists(uri))
            {
                using Stream stream = AssetLoader.Open(uri);
                Icon = new WindowIcon(stream);
            }
        }
        catch
        {
            // Ignore if asset cannot be loaded.
        }
    }

    private void BuildColorSubmenus()
    {
        foreach (var (label, color) in TextColorPresets)
        {
            var item = new MenuItem
            {
                Header = label,
                ToggleType = MenuItemToggleType.CheckBox
            };
            item.Click += (_, _) => UpdateTraySettings(_traySettings with { TextColorArgb = color.ToArgb() });
            _menuTextPresetItems.Add((item, color));
            MenuTextColorRoot.Items.Add(item);
        }

        _menuThermalBgItem = new MenuItem
        {
            Header = "Automático según temperatura",
            ToggleType = MenuItemToggleType.CheckBox
        };
        _menuThermalBgItem.Click += (_, _) => UpdateTraySettings(_traySettings with { UseThermalBackground = true });
        MenuBgColorRoot.Items.Add(_menuThermalBgItem);
        MenuBgColorRoot.Items.Add(new Separator());

        foreach (var (label, color) in BackgroundColorPresets)
        {
            var item = new MenuItem
            {
                Header = label,
                ToggleType = MenuItemToggleType.CheckBox
            };
            item.Click += (_, _) => UpdateTraySettings(_traySettings with
            {
                BackgroundColorArgb = color.ToArgb(),
                UseThermalBackground = false
            });
            _menuBgPresetItems.Add((item, color));
            MenuBgColorRoot.Items.Add(item);
        }
    }

    private NativeMenu BuildTrayNativeMenu()
    {
        var menu = new NativeMenu();
        menu.Items.Add(_trayToggleWindowItem);
        menu.Items.Add(_trayAutostartItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(_trayCpuMetricItem);
        menu.Items.Add(_trayGpuMetricItem);
        menu.Items.Add(_trayRamMetricItem);
        menu.Items.Add(_trayThermalBgItem);
        menu.Items.Add(new NativeMenuItemSeparator());

        var exitItem = new NativeMenuItem("Salir");
        exitItem.Click += (_, _) => ExitApplication();
        menu.Items.Add(exitItem);
        return menu;
    }

    private void RefreshMetrics()
    {
        HardwareSnapshot snapshot = _metricsProvider.ReadSnapshot();
        _lastSnapshot = snapshot;
        _rangeTracker.Record(snapshot);

        CpuCard.UpdateMetric(
            snapshot.CpuName,
            HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC),
            $"Mín: {HardwareSnapshot.FormatTemperature(_rangeTracker.CpuMinC)}   Máx: {HardwareSnapshot.FormatTemperature(_rangeTracker.CpuMaxC)}",
            snapshot.CpuTemperatureC ?? 0.0,
            snapshot.CpuLevel,
            snapshot.CpuDiagnostic ?? "Sensor CPU activo");

        GpuCard.UpdateMetric(
            snapshot.GpuName,
            HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC),
            $"Mín: {HardwareSnapshot.FormatTemperature(_rangeTracker.GpuMinC)}   Máx: {HardwareSnapshot.FormatTemperature(_rangeTracker.GpuMaxC)}",
            snapshot.GpuTemperatureC ?? 0.0,
            snapshot.GpuLevel,
            snapshot.GpuDiagnostic ?? "Sensor GPU activo");

        string ramValue = string.Create(CultureInfo.InvariantCulture, $"{snapshot.Memory.UsedPercent:0.0}%");
        string ramMin = _rangeTracker.RamMinPercent is double rMin
            ? string.Create(CultureInfo.InvariantCulture, $"{rMin:0.0}%")
            : "--";
        string ramMax = _rangeTracker.RamMaxPercent is double rMax
            ? string.Create(CultureInfo.InvariantCulture, $"{rMax:0.0}%")
            : "--";
        string ramDetail = string.Create(
            CultureInfo.InvariantCulture,
            $"En uso: {snapshot.Memory.UsedGigabytes:0.0} GB / {snapshot.Memory.TotalGigabytes:0.0} GB");

        RamCard.UpdateMetric(
            "Memoria física (/proc/meminfo)",
            ramValue,
            $"Mín: {ramMin}   Máx: {ramMax}",
            snapshot.Memory.UsedPercent,
            snapshot.Memory.Level,
            ramDetail);

        StatusReadingText.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Última lectura: {snapshot.CapturedAt:HH:mm:ss}");
        StatusSensorText.Text = _metricsProvider.IsCpuDriverReady
            ? "Sensores Linux: activos"
            : "Sensores Linux: hwmon limitado";

        UpdateCpuAlertBlinkState(snapshot);
        UpdateTrayIcons(snapshot);
    }

    private void UpdateCpuAlertBlinkState(HardwareSnapshot snapshot)
    {
        bool alertActive = TrayIconSettings.IsCpuTemperatureAlert(snapshot.CpuTemperatureC);
        if (alertActive && !_cpuBlinkTimer.IsEnabled)
        {
            _cpuBlinkRedPhase = true;
            _cpuBlinkTimer.Start();
        }
        else if (!alertActive && _cpuBlinkTimer.IsEnabled)
        {
            _cpuBlinkTimer.Stop();
            _cpuBlinkRedPhase = false;
        }
    }

    private void OnCpuBlinkTick()
    {
        if (!TrayIconSettings.IsCpuTemperatureAlert(_lastSnapshot.CpuTemperatureC))
        {
            _cpuBlinkTimer.Stop();
            _cpuBlinkRedPhase = false;
            return;
        }

        _cpuBlinkRedPhase = !_cpuBlinkRedPhase;
        UpdateTrayIcons(_lastSnapshot);
    }

    private void UpdateTrayIcons(HardwareSnapshot snapshot)
    {
        _cpuTrayIcon.IsVisible = _showTrayIcons && _traySettings.ShouldShowCpuIcon;
        _gpuRamTrayIcon.IsVisible = _showTrayIcons && _traySettings.ShouldShowGpuRamIcon;

        if (_cpuTrayIcon.IsVisible)
        {
            string cpuText = _traySettings.ResolveCpuEntry(snapshot) ?? "--°";
            DrawingColor textColor = _traySettings.ResolveCpuTextColor(snapshot.CpuTemperatureC, _cpuBlinkRedPhase);
            DrawingColor bgColor = _traySettings.UseThermalBackground
                ? SkiaTrayIconRenderer.ResolveLevelColor(snapshot.CpuLevel)
                : _traySettings.BackgroundColor;

            byte[] png = SkiaTrayIconRenderer.RenderPngBytes([cpuText], textColor, bgColor);
            using var ms = new MemoryStream(png);
            _cpuTrayIcon.Icon = new WindowIcon(ms);
            _cpuTrayIcon.ToolTipText = $"PC Monitor · CPU: {HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC)}";
        }

        if (_gpuRamTrayIcon.IsVisible)
        {
            IReadOnlyList<string> entries = _traySettings.ResolveGpuRamEntries(snapshot);
            DrawingColor bgColor = _traySettings.UseThermalBackground
                ? SkiaTrayIconRenderer.ResolveLevelColor(ResolveGpuRamLevel(snapshot))
                : _traySettings.BackgroundColor;

            byte[] png = SkiaTrayIconRenderer.RenderPngBytes(entries, _traySettings.TextColor, bgColor);
            using var ms = new MemoryStream(png);
            _gpuRamTrayIcon.Icon = new WindowIcon(ms);
            _gpuRamTrayIcon.ToolTipText = string.Create(
                CultureInfo.InvariantCulture,
                $"PC Monitor · GPU: {HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC)} | RAM: {snapshot.Memory.UsedPercent:0}%");
        }
    }

    private MetricLevel ResolveGpuRamLevel(HardwareSnapshot snapshot)
    {
        MetricLevel gpu = _traySettings.ShowGpu ? snapshot.GpuLevel : MetricLevel.Unavailable;
        MetricLevel ram = _traySettings.ShowRam ? snapshot.Memory.Level : MetricLevel.Unavailable;
        return (MetricLevel)Math.Max((int)gpu, (int)ram);
    }

    private void UpdateTraySettings(TrayIconSettings next)
    {
        _traySettings = next;
        _settingsStore.Save(next);
        SyncOptionChecks();
        UpdateTrayIcons(_lastSnapshot);
    }

    private void SyncOptionChecks()
    {
        _isUpdatingChecks = true;
        try
        {
            bool autostartEnabled = _autostartService.IsEnabled();

            AutostartCheckBox.IsChecked = autostartEnabled;
            MenuAutostart.IsChecked = autostartEnabled;
            _trayAutostartItem.IsChecked = autostartEnabled;

            ShowTaskbarCheckBox.IsChecked = ShowInTaskbar;
            ShowTrayCheckBox.IsChecked = _showTrayIcons;
            MinimizeToTrayCheckBox.IsChecked = _minimizeToTray;

            MenuShowTaskbar.IsChecked = ShowInTaskbar;
            MenuShowTray.IsChecked = _showTrayIcons;
            MenuMinimizeToTray.IsChecked = _minimizeToTray;

            MenuShowCpu.IsChecked = _traySettings.ShowCpu;
            MenuShowGpu.IsChecked = _traySettings.ShowGpu;
            MenuShowRam.IsChecked = _traySettings.ShowRam;

            _trayCpuMetricItem.IsChecked = _traySettings.ShowCpu;
            _trayGpuMetricItem.IsChecked = _traySettings.ShowGpu;
            _trayRamMetricItem.IsChecked = _traySettings.ShowRam;
            _trayThermalBgItem.IsChecked = _traySettings.UseThermalBackground;
            _trayToggleWindowItem.Header = IsVisible ? "Ocultar ventana" : "Mostrar ventana";

            if (_menuThermalBgItem is not null)
            {
                _menuThermalBgItem.IsChecked = _traySettings.UseThermalBackground;
            }

            foreach (var (item, color) in _menuTextPresetItems)
            {
                item.IsChecked = _traySettings.TextColorArgb == color.ToArgb();
            }

            foreach (var (item, color) in _menuBgPresetItems)
            {
                item.IsChecked = !_traySettings.UseThermalBackground && _traySettings.BackgroundColorArgb == color.ToArgb();
            }
        }
        finally
        {
            _isUpdatingChecks = false;
        }
    }

    private void ToggleWindowVisibility()
    {
        if (IsVisible)
        {
            HideToTray();
        }
        else
        {
            ShowInTaskbar = true;
            Show();
            WindowState = WindowState.Normal;
            Activate();
            SyncOptionChecks();
        }
    }

    private void HideToTray()
    {
        if (!_showTrayIcons)
        {
            _showTrayIcons = true;
            UpdateTrayIcons(_lastSnapshot);
        }

        ShowInTaskbar = false;
        Hide();
        SyncOptionChecks();
    }

    private void ToggleAutostart()
    {
        bool nextState = !_autostartService.IsEnabled();
        _autostartService.SetEnabled(nextState, startMinimizedToTray: true);
        SyncOptionChecks();
    }

    private void ExitApplication()
    {
        _allowExit = true;
        _refreshTimer.Stop();
        _cpuBlinkTimer.Stop();
        _cpuTrayIcon.IsVisible = false;
        _gpuRamTrayIcon.IsVisible = false;
        _shutdownAction();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!_allowExit && _minimizeToTray)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private void OnResetMinMaxClick(object? sender, RoutedEventArgs e)
    {
        _rangeTracker.Reset();
        RefreshMetrics();
    }

    private void OnHideToTrayClick(object? sender, RoutedEventArgs e) => HideToTray();

    private void OnExitClick(object? sender, RoutedEventArgs e) => ExitApplication();

    private void OnAutostartChanged(object? sender, RoutedEventArgs e)
    {
        if (_isUpdatingChecks) return;
        _autostartService.SetEnabled(AutostartCheckBox.IsChecked == true, startMinimizedToTray: true);
        SyncOptionChecks();
    }

    private void OnMenuToggleAutostartClick(object? sender, RoutedEventArgs e) => ToggleAutostart();

    private void OnShowTaskbarChanged(object? sender, RoutedEventArgs e)
    {
        if (_isUpdatingChecks) return;
        ShowInTaskbar = ShowTaskbarCheckBox.IsChecked == true;
        SyncOptionChecks();
    }

    private void OnShowTrayChanged(object? sender, RoutedEventArgs e)
    {
        if (_isUpdatingChecks) return;
        _showTrayIcons = ShowTrayCheckBox.IsChecked == true;
        UpdateTrayIcons(_lastSnapshot);
        SyncOptionChecks();
    }

    private void OnMinimizeToTrayChanged(object? sender, RoutedEventArgs e)
    {
        if (_isUpdatingChecks) return;
        _minimizeToTray = MinimizeToTrayCheckBox.IsChecked == true;
        SyncOptionChecks();
    }

    private void OnMenuToggleTaskbarClick(object? sender, RoutedEventArgs e)
    {
        ShowInTaskbar = !ShowInTaskbar;
        SyncOptionChecks();
    }

    private void OnMenuToggleTrayClick(object? sender, RoutedEventArgs e)
    {
        _showTrayIcons = !_showTrayIcons;
        UpdateTrayIcons(_lastSnapshot);
        SyncOptionChecks();
    }

    private void OnMenuToggleMinimizeToTrayClick(object? sender, RoutedEventArgs e)
    {
        _minimizeToTray = !_minimizeToTray;
        SyncOptionChecks();
    }

    private void OnToggleCpuMetricClick(object? sender, RoutedEventArgs e) =>
        UpdateTraySettings(_traySettings with { ShowCpu = !_traySettings.ShowCpu });

    private void OnToggleGpuMetricClick(object? sender, RoutedEventArgs e) =>
        UpdateTraySettings(_traySettings with { ShowGpu = !_traySettings.ShowGpu });

    private void OnToggleRamMetricClick(object? sender, RoutedEventArgs e) =>
        UpdateTraySettings(_traySettings with { ShowRam = !_traySettings.ShowRam });

    private void OnConfigureIconsClick(object? sender, RoutedEventArgs e)
    {
        var contextMenu = new ContextMenu();
        var cpuItem = new MenuItem { Header = "Temperatura CPU (°C)", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _traySettings.ShowCpu };
        cpuItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowCpu = !_traySettings.ShowCpu });

        var gpuItem = new MenuItem { Header = "Temperatura GPU (°C)", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _traySettings.ShowGpu };
        gpuItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowGpu = !_traySettings.ShowGpu });

        var ramItem = new MenuItem { Header = "Consumo RAM (%)", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _traySettings.ShowRam };
        ramItem.Click += (_, _) => UpdateTraySettings(_traySettings with { ShowRam = !_traySettings.ShowRam });

        var thermalItem = new MenuItem { Header = "Fondo automático térmico", ToggleType = MenuItemToggleType.CheckBox, IsChecked = _traySettings.UseThermalBackground };
        thermalItem.Click += (_, _) => UpdateTraySettings(_traySettings with { UseThermalBackground = !_traySettings.UseThermalBackground });

        contextMenu.Items.Add(cpuItem);
        contextMenu.Items.Add(gpuItem);
        contextMenu.Items.Add(ramItem);
        contextMenu.Items.Add(new Separator());
        contextMenu.Items.Add(thermalItem);
        contextMenu.Open(ConfigureIconsButton);
    }

    private async void OnAboutClick(object? sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "Acerca de PC Monitor",
            Width = 360,
            Height = 170,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = "PC Monitor para Linux (Debian / Ubuntu)",
                        FontWeight = FontWeight.Bold,
                        FontSize = 14
                    },
                    new TextBlock
                    {
                        Text = "Monitor de temperatura CPU, GPU y uso de RAM en tiempo real con iconos dinámicos en la bandeja y arranque automático.",
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12
                    }
                }
            }
        };

        await dialog.ShowDialog(this);
    }
}
