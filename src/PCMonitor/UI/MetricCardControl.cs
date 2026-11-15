using System.Drawing;
using System.Windows.Forms;
using PCMonitor.Models;

namespace PCMonitor.UI;

/// <summary>
/// Reusable dark-themed metric card (Atomic Design: Molecule) displaying one hardware measurement,
/// its device subtitle, a scaled level bar, and an optional diagnostic message.
/// </summary>
public sealed class MetricCardControl : Panel
{
    private readonly Panel _accentBar;
    private readonly Label _titleLabel;
    private readonly Label _deviceLabel;
    private readonly Label _valueLabel;
    private readonly Label _detailLabel;
    private readonly Panel _barTrack;
    private readonly Panel _barFill;

    public MetricCardControl(string title)
    {
        BackColor = Color.FromArgb(30, 41, 59);
        BorderStyle = BorderStyle.FixedSingle;
        Padding = new Padding(14, 10, 14, 10);
        Margin = new Padding(0, 0, 0, 10);
        Dock = DockStyle.Top;
        Height = 112;
        DoubleBuffered = true;

        _accentBar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 5,
            BackColor = Color.FromArgb(100, 116, 139)
        };

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 2, 4, 2)
        };

        var headerRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28
        };

        _titleLabel = new Label
        {
            Text = title,
            ForeColor = Color.FromArgb(203, 213, 225),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Dock = DockStyle.Left,
            AutoSize = true
        };

        _valueLabel = new Label
        {
            Text = "--",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            Dock = DockStyle.Right,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleRight
        };

        headerRow.Controls.Add(_valueLabel);
        headerRow.Controls.Add(_titleLabel);

        _deviceLabel = new Label
        {
            Text = "Detectando...",
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.5f),
            Dock = DockStyle.Top,
            Height = 18,
            AutoEllipsis = true
        };

        _barTrack = new Panel
        {
            Dock = DockStyle.Top,
            Height = 8,
            BackColor = Color.FromArgb(15, 23, 42),
            Margin = new Padding(0, 6, 0, 6)
        };

        _barFill = new Panel
        {
            Dock = DockStyle.Left,
            Width = 0,
            BackColor = Color.FromArgb(34, 197, 94)
        };
        _barTrack.Controls.Add(_barFill);

        _detailLabel = new Label
        {
            Text = string.Empty,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.5f),
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
            AutoEllipsis = true
        };

        content.Controls.Add(_detailLabel);
        content.Controls.Add(_barTrack);
        content.Controls.Add(_deviceLabel);
        content.Controls.Add(headerRow);

        Controls.Add(content);
        Controls.Add(_accentBar);
    }

    public void UpdateMetric(
        string deviceName,
        string valueText,
        double fillPercent,
        MetricLevel level,
        string detailText)
    {
        Color accent = ResolveAccentColor(level);
        _accentBar.BackColor = accent;
        _barFill.BackColor = accent;
        _deviceLabel.Text = deviceName;
        _valueLabel.Text = valueText;
        _detailLabel.Text = detailText;

        double clamped = Math.Clamp(fillPercent, 0.0, 100.0);
        int targetWidth = (int)Math.Round(_barTrack.ClientSize.Width * (clamped / 100.0));
        _barFill.Width = Math.Max(0, targetWidth);
    }

    private static Color ResolveAccentColor(MetricLevel level) => level switch
    {
        MetricLevel.Hot => Color.FromArgb(239, 68, 68),
        MetricLevel.Warm => Color.FromArgb(245, 158, 11),
        MetricLevel.Normal => Color.FromArgb(34, 197, 94),
        _ => Color.FromArgb(100, 116, 139)
    };
}
