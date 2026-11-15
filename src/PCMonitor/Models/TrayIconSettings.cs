using System.Drawing;

namespace PCMonitor.Models;

/// <summary>
/// User preferences controlling which measurements and colors appear on the system tray icons.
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

    public bool HasAnyMetricEnabled => ShowCpu || ShowGpu || ShowRam;

    public bool ShouldShowTemperatureIcon => ShowCpu || ShowGpu || !HasAnyMetricEnabled;

    public bool ShouldShowRamIcon => ShowRam;

    /// <summary>
    /// Formats the enabled CPU/GPU temperatures with the degree symbol for the thermal tray icon.
    /// Falls back to ["PC"] when all metrics are disabled so the tray menu stays reachable.
    /// </summary>
    public IReadOnlyList<string> ResolveTemperatureEntries(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var entries = new List<string>(capacity: 2);

        if (ShowCpu)
        {
            entries.Add($"{FormatRoundedTemperature(snapshot.CpuTemperatureC)}°");
        }

        if (ShowGpu)
        {
            entries.Add($"{FormatRoundedTemperature(snapshot.GpuTemperatureC)}°");
        }

        if (entries.Count == 0 && !ShowRam)
        {
            entries.Add("PC");
        }

        return entries;
    }

    /// <summary>
    /// Formats the RAM usage percentage with the percent symbol for the RAM tray icon.
    /// </summary>
    public string? ResolveRamEntry(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!ShowRam)
        {
            return null;
        }

        if (double.IsNaN(snapshot.Memory.UsedPercent) || snapshot.Memory.UsedPercent < 0)
        {
            return "--%";
        }

        double clamped = Math.Clamp(snapshot.Memory.UsedPercent, 0.0, 100.0);
        return $"{Math.Round(clamped):0}%";
    }

    private static string FormatRoundedTemperature(double? value)
    {
        if (value is null || double.IsNaN(value.Value))
        {
            return "--";
        }

        return $"{Math.Clamp((int)Math.Round(value.Value), 0, 999)}";
    }
}
