using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using PCMonitor.Models;
using PCMonitor.Services;

namespace PCMonitor.UI;

/// <summary>
/// Simple, lightweight Windows monitoring dashboard showing CPU temperature, GPU temperature,
/// RAM consumption, and controls to show/hide taskbar and system tray icons.
/// </summary>
public sealed class MainForm : Form, IWindowVisibilityTarget
{
    private const int DefaultRefreshIntervalMs = 1000;

    private readonly ISystemMetricsProvider _metricsProvider;
    private readonly DynamicTrayIconRenderer _trayRenderer;
    private readonly WindowVisibilityController _visibilityController;
    private readonly System.Windows.Forms.Timer _refreshTimer;

    private readonly MetricCardControl _cpuCard;
    private readonly MetricCardControl _gpuCard;
    private readonly MetricCardControl _ramCard;

    private readonly CheckBox _showTaskbarCheckBox;
    private readonly CheckBox _showTrayCheckBox;
    private readonly CheckBox _minimizeToTrayCheckBox;
    private readonly Button _hideToTrayButton;
    private readonly Button _elevateButton;
    private readonly Label _footerLabel;

    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _toggleWindowMenuItem;
    private readonly ToolStripMenuItem _toggleTaskbarMenuItem;

    private bool _isUpdatingChecks;
    private bool _allowExit;

    public MainForm(ISystemMetricsProvider metricsProvider)
    {
        _metricsProvider = metricsProvider ?? throw new ArgumentNullException(nameof(metricsProvider));
        _trayRenderer = new DynamicTrayIconRenderer();
        _visibilityController = new WindowVisibilityController(this);

        Text = "PC Monitor";
        ClientSize = new Size(460, 560);
        MinimumSize = new Size(420, 540);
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
            Text = "Temperaturas en tiempo real y uso de memoria RAM",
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
            Height = 148,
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

        _hideToTrayButton = new Button
        {
            Text = "Ocultar ventana a bandeja",
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(51, 65, 85),
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Padding = new Padding(6, 2, 6, 2)
        };
        _hideToTrayButton.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        _hideToTrayButton.Click += (_, _) => _visibilityController.HideWindowToTray();

        _elevateButton = new Button
        {
            Text = "Reiniciar como Admin (CPU)",
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(180, 83, 9),
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Visible = !_metricsProvider.IsElevated,
            Padding = new Padding(6, 2, 6, 2)
        };
        _elevateButton.FlatAppearance.BorderColor = Color.FromArgb(217, 119, 6);
        _elevateButton.Click += (_, _) => RestartAsAdministrator();

        actionRow.Controls.Add(_hideToTrayButton);
        actionRow.Controls.Add(_elevateButton);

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
        var exitMenuItem = new ToolStripMenuItem("Salir", null, (_, _) => ExitApplication());

        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add(_toggleWindowMenuItem);
        trayMenu.Items.Add(_toggleTaskbarMenuItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(exitMenuItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "PC Monitor",
            ContextMenuStrip = trayMenu,
            Icon = _trayRenderer.RenderTemperatureIcon(null, MetricLevel.Unavailable),
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => _visibilityController.ToggleWindow();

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

        _notifyIcon.Visible = state.ShowTrayIcon;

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
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _trayRenderer.Dispose();
            _metricsProvider.Dispose();
        }

        base.Dispose(disposing);
    }

    private void RefreshMetrics()
    {
        try
        {
            HardwareSnapshot snapshot = _metricsProvider.ReadSnapshot();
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

        _elevateButton.Visible = !_metricsProvider.IsElevated && snapshot.CpuTemperatureC is null;
        _footerLabel.Text = $"Última lectura: {snapshot.CapturedAt:HH:mm:ss} · Intervalo: 1 s";

        UpdateTrayIcon(snapshot);
    }

    private void UpdateTrayIcon(HardwareSnapshot snapshot)
    {
        Icon icon = _trayRenderer.RenderTemperatureIcon(snapshot.CpuTemperatureC, snapshot.CpuLevel);
        _notifyIcon.Icon = icon;

        string tooltip = $"CPU: {HardwareSnapshot.FormatTemperature(snapshot.CpuTemperatureC)} | " +
                         $"GPU: {HardwareSnapshot.FormatTemperature(snapshot.GpuTemperatureC)} | " +
                         $"RAM: {snapshot.Memory.UsedPercent:0}%";
        // NotifyIcon.Text is limited to 63 characters on Windows.
        _notifyIcon.Text = tooltip.Length <= 63 ? tooltip : tooltip[..63];
    }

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
