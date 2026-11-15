using System.Drawing;

namespace PCMonitor.Models;

/// <summary>
/// User preferences controlling which measurements and colors appear on the system tray icon.
/// </summary>
public sealed record TrayIconSettings(
    bool ShowCpu,
    bool ShowGpu,
    bool ShowRam,
    int TextColorArgb,
    int BackgroundColorArgb,
    bool UseThermalBackground)
{
    public static TrayIconSettings Default { get; } = new(
        ShowCpu: true,
        ShowGpu: true,
        ShowRam: true,
        TextColorArgb: Color.White.ToArgb(),
        BackgroundColorArgb: Color.FromArgb(15, 23, 42).ToArgb(),
        UseThermalBackground: false);

    public Color TextColor => Color.FromArgb(TextColorArgb);

    public Color BackgroundColor => Color.FromArgb(BackgroundColorArgb);

    /// <summary>
    /// Formats the enabled measurements in fixed order (CPU, GPU, RAM) for compact tray rendering.
    /// </summary>
    public IReadOnlyList<string> ResolveEntries(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var entries = new List<string>(capacity: 3);

        if (ShowCpu)
        {
            entries.Add(FormatRoundedValue(snapshot.CpuTemperatureC));
        }

        if (ShowGpu)
        {
            entries.Add(FormatRoundedValue(snapshot.GpuTemperatureC));
        }

        if (ShowRam)
        {
            double clampedRam = Math.Clamp(snapshot.Memory.UsedPercent, 0.0, 100.0);
            entries.Add(double.IsNaN(snapshot.Memory.UsedPercent) ? "--" : $"{Math.Round(clampedRam):0}");
        }

        return entries;
    }

    private static string FormatRoundedValue(double? value)
    {
        if (value is null || double.IsNaN(value.Value))
        {
            return "--";
        }

        return $"{Math.Clamp((int)Math.Round(value.Value), 0, 999)}";
    }
}
