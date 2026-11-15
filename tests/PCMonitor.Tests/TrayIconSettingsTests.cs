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
    public void ResolveGpuRamEntries_FormatsGpuAndRamWithSymbols()
    {
        TrayIconSettings settings = TrayIconSettings.Default;
        IReadOnlyList<string> entries = settings.ResolveGpuRamEntries(SampleSnapshot());

        Assert.Equal(["46°", "63%"], entries);
        Assert.True(settings.ShouldShowGpuRamIcon);
    }

    [Fact]
    public void ResolveGpuRamEntries_FormatsMissingGpuAndHidesIconWhenOnlyCpuSelected()
    {
        IReadOnlyList<string> missingGpu = TrayIconSettings.Default.ResolveGpuRamEntries(SampleSnapshot(gpu: null));
        Assert.Equal(["--°", "63%"], missingGpu);

        TrayIconSettings cpuOnly = TrayIconSettings.Default with { ShowCpu = true, ShowGpu = false, ShowRam = false };
        Assert.Empty(cpuOnly.ResolveGpuRamEntries(SampleSnapshot()));
        Assert.False(cpuOnly.ShouldShowGpuRamIcon);
        Assert.True(cpuOnly.ShouldShowCpuIcon);
    }

    [Fact]
    public void ResolveGpuRamEntries_FallsBackToPcLabelWhenAllMetricsDisabled()
    {
        TrayIconSettings none = TrayIconSettings.Default with { ShowCpu = false, ShowGpu = false, ShowRam = false };

        Assert.Equal(["PC"], none.ResolveGpuRamEntries(SampleSnapshot()));
        Assert.True(none.ShouldShowGpuRamIcon);
        Assert.False(none.ShouldShowCpuIcon);
    }

    [Fact]
    public void ResolveCpuEntry_FormatsTemperatureWithDegreeSymbolOrReturnsNullWhenDisabled()
    {
        TrayIconSettings settings = TrayIconSettings.Default;
        Assert.Equal("59°", settings.ResolveCpuEntry(SampleSnapshot()));

        TrayIconSettings missing = settings with { ShowCpu = true };
        Assert.Equal("--°", missing.ResolveCpuEntry(SampleSnapshot(cpu: null)));

        TrayIconSettings disabled = settings with { ShowCpu = false };
        Assert.Null(disabled.ResolveCpuEntry(SampleSnapshot()));
    }

    [Fact]
    public void IsCpuTemperatureAlert_TriggersStrictlyAbove82Degrees()
    {
        Assert.False(TrayIconSettings.IsCpuTemperatureAlert(null));
        Assert.False(TrayIconSettings.IsCpuTemperatureAlert(double.NaN));
        Assert.False(TrayIconSettings.IsCpuTemperatureAlert(81.9));
        Assert.False(TrayIconSettings.IsCpuTemperatureAlert(82.0));
        Assert.True(TrayIconSettings.IsCpuTemperatureAlert(82.1));
    }

    [Fact]
    public void ResolveCpuTextColor_BlinksBetweenRedAndChosenColorOnlyAbove82Degrees()
    {
        Color chosenColor = Color.FromArgb(0, 255, 255);
        TrayIconSettings settings = TrayIconSettings.Default with { TextColorArgb = chosenColor.ToArgb() };

        Assert.Equal(TrayIconSettings.CpuAlertRedColor.ToArgb(), settings.ResolveCpuTextColor(83.0, isBlinkRedPhase: true).ToArgb());
        Assert.Equal(chosenColor.ToArgb(), settings.ResolveCpuTextColor(83.0, isBlinkRedPhase: false).ToArgb());

        // Drops at or below 82°C -> always restores chosen color, even if blink phase was red.
        Assert.Equal(chosenColor.ToArgb(), settings.ResolveCpuTextColor(82.0, isBlinkRedPhase: true).ToArgb());
        Assert.Equal(chosenColor.ToArgb(), settings.ResolveCpuTextColor(75.0, isBlinkRedPhase: true).ToArgb());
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

        using Bitmap tempBitmap = DynamicTrayIconRenderer.RenderBitmap(["59°", "46°"], Color.White, Color.Transparent);
        (int minX, int maxX, int minY, int maxY) = MeasureNonTransparentBounds(tempBitmap);
        Assert.True(maxX - minX >= 22, $"Expected wide glyph fill, got {maxX - minX}px");
        Assert.True(maxY - minY >= 24, $"Expected tall glyph fill, got {maxY - minY}px");

        using Bitmap ramBitmap = DynamicTrayIconRenderer.RenderBitmap(["63%"], Color.White, Color.Transparent);
        (int rMinX, int rMaxX, int rMinY, int rMaxY) = MeasureNonTransparentBounds(ramBitmap);
        Assert.True(rMaxX - rMinX >= 24, $"Expected wide RAM fill, got {rMaxX - rMinX}px");
        Assert.True(rMaxY - rMinY >= 20, $"Expected tall RAM fill, got {rMaxY - rMinY}px");
    }

    [Fact]
    public void EmbeddedAppIcon_LoadsAsValidIcon()
    {
        using Stream? stream = typeof(PCMonitor.UI.MainForm).Assembly
            .GetManifestResourceStream("PCMonitor.Assets.pc-monitor.ico");

        Assert.NotNull(stream);
        using var icon = new Icon(stream!);
        Assert.True(icon.Width > 0 && icon.Height > 0);
    }

    private static (int MinX, int MaxX, int MinY, int MaxY) MeasureNonTransparentBounds(Bitmap bitmap)
    {
        int minX = bitmap.Width;
        int maxX = 0;
        int minY = bitmap.Height;
        int maxY = 0;

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A > 20)
                {
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
            }
        }

        return (minX, maxX, minY, maxY);
    }
}
