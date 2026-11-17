using Avalonia.Controls;
using Avalonia.Media;
using PCMonitor.Models;

namespace PCMonitor.UI;

public sealed partial class MetricCardView : UserControl
{
    public MetricCardView()
    {
        InitializeComponent();
    }

    public string CardTitle
    {
        get => TitleText.Text ?? string.Empty;
        set => TitleText.Text = value;
    }

    public void UpdateMetric(
        string deviceName,
        string valueText,
        string rangeText,
        double fillPercent,
        MetricLevel level,
        string detailText)
    {
        IBrush accent = ResolveAccentBrush(level);
        ValueText.Foreground = accent;
        MetricBar.Foreground = accent;
        DeviceText.Text = $"Modelo: {deviceName}";
        ValueText.Text = valueText;
        RangeText.Text = rangeText;
        MetricBar.Value = Math.Clamp(fillPercent, 0.0, 100.0);
        DetailText.Text = detailText;
    }

    private static IBrush ResolveAccentBrush(MetricLevel level) => level switch
    {
        MetricLevel.Hot => new SolidColorBrush(Color.FromRgb(220, 38, 38)),
        MetricLevel.Warm => new SolidColorBrush(Color.FromRgb(217, 119, 6)),
        MetricLevel.Normal => new SolidColorBrush(Color.FromRgb(21, 128, 61)),
        _ => new SolidColorBrush(Color.FromRgb(100, 116, 139))
    };
}
