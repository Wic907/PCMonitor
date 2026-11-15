using System.Drawing;
using PCMonitor.Models;
using PCMonitor.Services;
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
    public void ResolveTemperatureEntries_FormatsCpuAndGpuWithDegreeSymbol()
    {
        TrayIconSettings settings = TrayIconSettings.Default;
        IReadOnlyList<string> entries = settings.ResolveTemperatureEntries(SampleSnapshot());

        Assert.Equal(["59°", "46°"], entries);
        Assert.True(settings.ShouldShowTemperatureIcon);
    }

    [Fact]
    public void ResolveTemperatureEntries_FormatsMissingCpuAndHidesIconWhenOnlyRamSelected()
    {
        IReadOnlyList<string> missingCpu = TrayIconSettings.Default.ResolveTemperatureEntries(SampleSnapshot(cpu: null));
        Assert.Equal(["--°", "46°"], missingCpu);

        TrayIconSettings ramOnly = TrayIconSettings.Default with { ShowCpu = false, ShowGpu = false, ShowRam = true };
        Assert.Empty(ramOnly.ResolveTemperatureEntries(SampleSnapshot()));
        Assert.False(ramOnly.ShouldShowTemperatureIcon);
        Assert.True(ramOnly.ShouldShowRamIcon);
    }

    [Fact]
    public void ResolveTemperatureEntries_FallsBackToPcLabelWhenAllMetricsDisabled()
    {
        TrayIconSettings none = TrayIconSettings.Default with { ShowCpu = false, ShowGpu = false, ShowRam = false };

        Assert.Equal(["PC"], none.ResolveTemperatureEntries(SampleSnapshot()));
        Assert.True(none.ShouldShowTemperatureIcon);
        Assert.False(none.ShouldShowRamIcon);
    }

    [Fact]
    public void ResolveRamEntry_FormatsUsageWithPercentSymbolOrReturnsNullWhenDisabled()
    {
        TrayIconSettings settings = TrayIconSettings.Default;
        Assert.Equal("63%", settings.ResolveRamEntry(SampleSnapshot()));

        TrayIconSettings disabled = settings with { ShowRam = false };
        Assert.Null(disabled.ResolveRamEntry(SampleSnapshot()));
    }

    [Fact]
    public void DynamicTrayIconRenderer_RendersTemperatureAndRamIconsCleanly()
    {
        using var renderer = new DynamicTrayIconRenderer();
        using Icon tempIcon = renderer.RenderEntries(["59°", "46°"], Color.White, Color.Black);
        Assert.Equal(32, tempIcon.Width);
        Assert.Equal(32, tempIcon.Height);

        Icon ramIcon = renderer.RenderEntries(["63%"], Color.Cyan, Color.Transparent);
        Assert.Equal(32, ramIcon.Width);
        Assert.Equal(32, ramIcon.Height);
    }
}
