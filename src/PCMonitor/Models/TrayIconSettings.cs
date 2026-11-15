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

    public const double CpuAlertThresholdC = HardwareSnapshot.HotTemperatureThresholdC;
    public static readonly Color CpuAlertRedColor = Color.FromArgb(220, 53, 69);

    public Color TextColor => Color.FromArgb(TextColorArgb);

    public Color BackgroundColor => Color.FromArgb(BackgroundColorArgb);

    public bool HasAnyMetricEnabled => ShowCpu || ShowGpu || ShowRam;

    public bool ShouldShowGpuRamIcon => ShowGpu || ShowRam || !HasAnyMetricEnabled;

    public bool ShouldShowCpuIcon => ShowCpu;

    /// <summary>
    /// Formats the enabled GPU temperature and RAM usage for the combined GPU/RAM tray icon.
    /// Falls back to ["PC"] when all metrics are disabled so the tray menu stays reachable.
    /// </summary>
    public IReadOnlyList<string> ResolveGpuRamEntries(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var entries = new List<string>(capacity: 2);

        if (ShowGpu)
        {
            entries.Add($"{FormatRoundedTemperature(snapshot.GpuTemperatureC)}°");
        }

        if (ShowRam)
        {
            entries.Add(FormatRoundedPercent(snapshot.Memory.UsedPercent));
        }

        if (entries.Count == 0 && !ShowCpu)
        {
            entries.Add("PC");
        }

        return entries;
    }

    /// <summary>
    /// Formats the CPU temperature with the degree symbol for the dedicated CPU tray icon.
    /// </summary>
    public string? ResolveCpuEntry(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!ShowCpu)
        {
            return null;
        }

        return $"{FormatRoundedTemperature(snapshot.CpuTemperatureC)}°";
    }

    public static bool IsCpuTemperatureAlert(double? cpuTemperatureC)
    {
        return cpuTemperatureC is double temp
            && !double.IsNaN(temp)
            && temp > CpuAlertThresholdC;
    }

    public Color ResolveCpuTextColor(double? cpuTemperatureC, bool isBlinkRedPhase)
    {
        return IsCpuTemperatureAlert(cpuTemperatureC) && isBlinkRedPhase
            ? CpuAlertRedColor
            : TextColor;
    }

    private static string FormatRoundedPercent(double usedPercent)
    {
        if (double.IsNaN(usedPercent) || usedPercent < 0)
        {
            return "--%";
        }

        double clamped = Math.Clamp(usedPercent, 0.0, 100.0);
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
