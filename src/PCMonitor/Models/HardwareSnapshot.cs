using System.Globalization;

namespace PCMonitor.Models;

/// <summary>
/// Thermal or utilization severity level used to color-code UI indicators.
/// </summary>
public enum MetricLevel
{
    Unavailable,
    Normal,
    Warm,
    Hot
}

/// <summary>
/// Physical RAM snapshot obtained from Windows memory APIs.
/// </summary>
public sealed record MemoryStatus(
    ulong TotalBytes,
    ulong AvailableBytes,
    double UsedPercent)
{
    public ulong UsedBytes => TotalBytes >= AvailableBytes ? TotalBytes - AvailableBytes : 0;

    public double UsedGigabytes => UsedBytes / (1024.0 * 1024.0 * 1024.0);

    public double TotalGigabytes => TotalBytes / (1024.0 * 1024.0 * 1024.0);

    public MetricLevel Level => HardwareSnapshot.ClassifyMemoryUsage(UsedPercent);
}

/// <summary>
/// Point-in-time hardware reading covering CPU temperature, GPU temperature, and RAM consumption.
/// </summary>
public sealed record HardwareSnapshot(
    string CpuName,
    double? CpuTemperatureC,
    string? CpuDiagnostic,
    string GpuName,
    double? GpuTemperatureC,
    string? GpuDiagnostic,
    MemoryStatus Memory,
    DateTimeOffset CapturedAt)
{
    public const double WarmTemperatureThresholdC = 65.0;
    public const double HotTemperatureThresholdC = 82.0;
    public const double WarmMemoryThresholdPercent = 70.0;
    public const double HotMemoryThresholdPercent = 88.0;

    public static HardwareSnapshot Empty { get; } = new(
        CpuName: "CPU",
        CpuTemperatureC: null,
        CpuDiagnostic: "Leyendo sensores...",
        GpuName: "GPU",
        GpuTemperatureC: null,
        GpuDiagnostic: "Leyendo sensores...",
        Memory: new MemoryStatus(0, 0, 0),
        CapturedAt: DateTimeOffset.MinValue);

    public MetricLevel CpuLevel => ClassifyTemperature(CpuTemperatureC);

    public MetricLevel GpuLevel => ClassifyTemperature(GpuTemperatureC);

    public static MetricLevel ClassifyTemperature(double? temperatureC)
    {
        if (temperatureC is null || double.IsNaN(temperatureC.Value))
        {
            return MetricLevel.Unavailable;
        }

        if (temperatureC.Value >= HotTemperatureThresholdC)
        {
            return MetricLevel.Hot;
        }

        if (temperatureC.Value >= WarmTemperatureThresholdC)
        {
            return MetricLevel.Warm;
        }

        return MetricLevel.Normal;
    }

    public static MetricLevel ClassifyMemoryUsage(double usedPercent)
    {
        if (double.IsNaN(usedPercent) || usedPercent < 0)
        {
            return MetricLevel.Unavailable;
        }

        if (usedPercent >= HotMemoryThresholdPercent)
        {
            return MetricLevel.Hot;
        }

        if (usedPercent >= WarmMemoryThresholdPercent)
        {
            return MetricLevel.Warm;
        }

        return MetricLevel.Normal;
    }

    public static string FormatTemperature(double? temperatureC) =>
        temperatureC is null || double.IsNaN(temperatureC.Value)
            ? "-- °C"
            : string.Create(CultureInfo.InvariantCulture, $"{temperatureC.Value:0.0} °C");
}
