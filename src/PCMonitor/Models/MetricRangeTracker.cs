namespace PCMonitor.Models;

/// <summary>
/// Tracks minimum and maximum observed readings during the current monitoring session.
/// </summary>
public sealed class MetricRangeTracker
{
    public double? CpuMinC { get; private set; }
    public double? CpuMaxC { get; private set; }
    public double? GpuMinC { get; private set; }
    public double? GpuMaxC { get; private set; }
    public double? RamMinPercent { get; private set; }
    public double? RamMaxPercent { get; private set; }

    public void Record(HardwareSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        (CpuMinC, CpuMaxC) = UpdateMinMax(CpuMinC, CpuMaxC, snapshot.CpuTemperatureC);
        (GpuMinC, GpuMaxC) = UpdateMinMax(GpuMinC, GpuMaxC, snapshot.GpuTemperatureC);

        double? ramValue = double.IsNaN(snapshot.Memory.UsedPercent) || snapshot.Memory.UsedPercent < 0
            ? null
            : snapshot.Memory.UsedPercent;
        (RamMinPercent, RamMaxPercent) = UpdateMinMax(RamMinPercent, RamMaxPercent, ramValue);
    }

    public void Reset()
    {
        CpuMinC = null;
        CpuMaxC = null;
        GpuMinC = null;
        GpuMaxC = null;
        RamMinPercent = null;
        RamMaxPercent = null;
    }

    private static (double? Min, double? Max) UpdateMinMax(double? currentMin, double? currentMax, double? sample)
    {
        if (sample is null || double.IsNaN(sample.Value))
        {
            return (currentMin, currentMax);
        }

        double nextMin = currentMin is null ? sample.Value : Math.Min(currentMin.Value, sample.Value);
        double nextMax = currentMax is null ? sample.Value : Math.Max(currentMax.Value, sample.Value);
        return (nextMin, nextMax);
    }
}
