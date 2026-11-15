using PCMonitor.Models;
using Xunit;

namespace PCMonitor.Tests;

public sealed class MetricRangeTrackerTests
{
    private static HardwareSnapshot Snapshot(double? cpu, double? gpu, double ram) => new(
        CpuName: "CPU",
        CpuTemperatureC: cpu,
        CpuDiagnostic: null,
        GpuName: "GPU",
        GpuTemperatureC: gpu,
        GpuDiagnostic: null,
        Memory: new MemoryStatus(16_000_000_000, 8_000_000_000, ram),
        CapturedAt: DateTimeOffset.UtcNow);

    [Fact]
    public void Record_TracksMinAndMaxAndIgnoresMissingSamples()
    {
        var tracker = new MetricRangeTracker();

        tracker.Record(Snapshot(null, 45.0, 50.0));
        tracker.Record(Snapshot(52.0, 61.0, 64.5));
        tracker.Record(Snapshot(48.0, 55.0, 42.0));

        Assert.Equal(48.0, tracker.CpuMinC);
        Assert.Equal(52.0, tracker.CpuMaxC);
        Assert.Equal(45.0, tracker.GpuMinC);
        Assert.Equal(61.0, tracker.GpuMaxC);
        Assert.Equal(42.0, tracker.RamMinPercent);
        Assert.Equal(64.5, tracker.RamMaxPercent);
    }

    [Fact]
    public void Reset_ClearsAllRecordedExtrema()
    {
        var tracker = new MetricRangeTracker();
        tracker.Record(Snapshot(55.0, 48.0, 60.0));

        tracker.Reset();

        Assert.Null(tracker.CpuMinC);
        Assert.Null(tracker.CpuMaxC);
        Assert.Null(tracker.GpuMinC);
        Assert.Null(tracker.GpuMaxC);
        Assert.Null(tracker.RamMinPercent);
        Assert.Null(tracker.RamMaxPercent);
    }
}
