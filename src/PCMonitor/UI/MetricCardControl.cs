using System.Drawing;
using System.Windows.Forms;
using PCMonitor.Models;

namespace PCMonitor.UI;

/// <summary>
/// Core Temp-inspired GroupBox molecule displaying a hardware device name, crisp white inset
/// readout strip (current, min, max values), scaled progress bar, and status detail line.
/// </summary>
public sealed class MetricCardControl : GroupBox
{
    private readonly Label _deviceLabel;
    private readonly Label _currentCaptionLabel;
    private readonly Label _valueLabel;
    private readonly Label _rangeLabel;
    private readonly Label _detailLabel;
    private readonly Panel _barTrack;
    private readonly Panel _barFill;

    public MetricCardControl(string title)
    {
        Text = title;
        Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        ForeColor = Color.FromArgb(30, 41, 59);
        BackColor = SystemColors.Control;
        Dock = DockStyle.Top;
        Height = 108;
        Padding = new Padding(10, 4, 10, 8);
        Margin = new Padding(0, 0, 0, 6);
        DoubleBuffered = true;

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Control
        };

        _deviceLabel = new Label
        {
            Text = "Modelo: Detectando...",
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Dock = DockStyle.Top,
            Height = 18,
            AutoEllipsis = true
        };

        var readoutPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(8, 2, 8, 2)
        };

        _currentCaptionLabel = new Label
        {
            Text = "Actual:",
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Dock = DockStyle.Left,
            Width = 48,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _valueLabel = new Label
        {
            Text = "--",
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Consolas", 13f, FontStyle.Bold),
            Dock = DockStyle.Left,
            Width = 105,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _rangeLabel = new Label
        {
            Text = "Mín: --   Máx: --",
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        };

        readoutPanel.Controls.Add(_rangeLabel);
        readoutPanel.Controls.Add(_valueLabel);
        readoutPanel.Controls.Add(_currentCaptionLabel);

        _barTrack = new Panel
        {
            Dock = DockStyle.Top,
            Height = 6,
            BackColor = Color.FromArgb(203, 213, 225)
        };

        _barFill = new Panel
        {
            Dock = DockStyle.Left,
            Width = 0,
            BackColor = Color.FromArgb(22, 163, 74)
        };
        _barTrack.Controls.Add(_barFill);

        _detailLabel = new Label
        {
            Text = string.Empty,
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Segoe UI", 8f, FontStyle.Regular),
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 3, 0, 0),
            AutoEllipsis = true
        };

        content.Controls.Add(_detailLabel);
        content.Controls.Add(_barTrack);
        content.Controls.Add(CreateSpacer(4));
        content.Controls.Add(readoutPanel);
        content.Controls.Add(CreateSpacer(2));
        content.Controls.Add(_deviceLabel);

        Controls.Add(content);
    }

    public void UpdateMetric(
        string deviceName,
        string valueText,
        string rangeText,
        double fillPercent,
        MetricLevel level,
        string detailText)
    {
        Color accent = ResolveAccentColor(level);
        _valueLabel.ForeColor = accent;
        _barFill.BackColor = accent;
        _deviceLabel.Text = $"Modelo: {deviceName}";
        _valueLabel.Text = valueText;
        _rangeLabel.Text = rangeText;
        _detailLabel.Text = detailText;

        double clamped = Math.Clamp(fillPercent, 0.0, 100.0);
        int targetWidth = (int)Math.Round(_barTrack.ClientSize.Width * (clamped / 100.0));
        _barFill.Width = Math.Max(0, targetWidth);
    }

    private static Panel CreateSpacer(int height) => new()
    {
        Dock = DockStyle.Top,
        Height = height,
        BackColor = Color.Transparent
    };

    private static Color ResolveAccentColor(MetricLevel level) => level switch
    {
        MetricLevel.Hot => Color.FromArgb(220, 38, 38),
        MetricLevel.Warm => Color.FromArgb(217, 119, 6),
        MetricLevel.Normal => Color.FromArgb(21, 128, 61),
        _ => Color.FromArgb(100, 116, 139)
    };
}
