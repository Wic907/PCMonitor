using System.Drawing;
using PCMonitor.Models;
using Xunit;

namespace PCMonitor.Tests;

public sealed class TrayIconSettingsTests
{
    private static HardwareSnapshot SampleSnapshot(double? cpu = 58.6, double? gpu = 46.2, double ram = 63.4) => new(
        CpuName: "AMD Ryzen 7 3700X",
        CpuTemperatureC: cpu,
        CpuDiagnostic: null,
        GpuName: "AMD Radeon RX 9060",
        GpuTemperatureC: gpu,
        GpuDiagnostic: null,
        Memory: new MemoryStatus(16_000_000_000, 5_856_000_000, ram),
        CapturedAt: DateTimeOffset.UtcNow);

    [Fact]
    public void ResolveEntries_ReturnsSelectedMetricsInOrder()
    {
        TrayIconSettings settings = TrayIconSettings.Default;
        IReadOnlyList<string> entries = settings.ResolveEntries(SampleSnapshot());

        Assert.Equal(["59", "46", "63"], entries);
    }

    [Fact]
    public void ResolveEntries_RespectsIndividualMetricToggles()
    {
        TrayIconSettings settings = TrayIconSettings.Default with
        {
            ShowCpu = false,
            ShowGpu = true,
            ShowRam = true
        };

        Assert.Equal(["46", "63"], settings.ResolveEntries(SampleSnapshot()));

        TrayIconSettings none = settings with { ShowGpu = false, ShowRam = false };
        Assert.Empty(none.ResolveEntries(SampleSnapshot()));
    }

    [Fact]
    public void ResolveEntries_FormatsMissingCpuAsDashes()
    {
        IReadOnlyList<string> entries = TrayIconSettings.Default.ResolveEntries(SampleSnapshot(cpu: null));

        Assert.Equal(["--", "46", "63"], entries);
    }

    [Fact]
    public void ColorProperties_RoundTripArgbValues()
    {
        TrayIconSettings custom = TrayIconSettings.Default with
        {
            TextColorArgb = Color.Yellow.ToArgb(),
            BackgroundColorArgb = Color.Transparent.ToArgb(),
            UseThermalBackground = false
        };

        Assert.Equal(Color.Yellow.ToArgb(), custom.TextColor.ToArgb());
        Assert.Equal(0, custom.BackgroundColor.A);
    }
}
