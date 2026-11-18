using System.Drawing;
using PCMonitor.Models;
using PCMonitor.Services;
using SkiaSharp;
using Xunit;

namespace PCMonitor.Linux.Tests;

public sealed class LinuxMetricsAndRendererTests
{
    [Fact]
    public void ParseMemInfo_WithMemAvailable_ComputesExpectedUsage()
    {
        const string sample = """
            MemTotal:       16384000 kB
            MemFree:         2048000 kB
            MemAvailable:    8192000 kB
            Buffers:          512000 kB
            Cached:          4096000 kB
            """;

        MemoryStatus status = LinuxMemoryMetricsReader.ParseMemInfo(sample);

        Assert.Equal(16384000UL * 1024UL, status.TotalBytes);
        Assert.Equal(8192000UL * 1024UL, status.AvailableBytes);
        Assert.Equal(50.0, status.UsedPercent, precision: 2);
    }

    [Fact]
    public void ParseMemInfo_WithoutMemAvailable_FallsBackToFreeBuffersCached()
    {
        const string sample = """
            MemTotal:       10000000 kB
            MemFree:         2000000 kB
            Buffers:          500000 kB
            Cached:          2500000 kB
            """;

        MemoryStatus status = LinuxMemoryMetricsReader.ParseMemInfo(sample);

        Assert.Equal(5000000UL * 1024UL, status.AvailableBytes);
        Assert.Equal(50.0, status.UsedPercent, precision: 2);
    }

    [Fact]
    public void LinuxMemoryMetricsReader_ReadsLiveProcMemInfo()
    {
        var reader = new LinuxMemoryMetricsReader();
        MemoryStatus status = reader.Read();

        Assert.True(status.TotalBytes > 0);
        Assert.InRange(status.UsedPercent, 0.0, 100.0);
    }

    [Fact]
    public void ParseCpuName_ExtractsModelName()
    {
        const string cpuInfo = """
            processor       : 0
            vendor_id       : AuthenticAMD
            model name      : AMD Ryzen 7 7800X3D 8-Core Processor
            cpu MHz         : 4200.000
            """;

        string name = LinuxCpuMetricsReader.ParseCpuName(cpuInfo);

        Assert.Equal("AMD Ryzen 7 7800X3D 8-Core Processor", name);
    }

    [Fact]
    public void LinuxCpuMetricsReader_ReadsSyntheticHwmonTree()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"pcmonitor-hwmon-{Guid.NewGuid():N}");
        try
        {
            string hwmon0 = Path.Combine(tempDir, "hwmon0");
            Directory.CreateDirectory(hwmon0);
            File.WriteAllText(Path.Combine(hwmon0, "name"), "coretemp\n");
            File.WriteAllText(Path.Combine(hwmon0, "temp1_label"), "Package id 0\n");
            File.WriteAllText(Path.Combine(hwmon0, "temp1_input"), "54250\n");

            var reader = new LinuxCpuMetricsReader(
                cpuInfoPath: Path.Combine(tempDir, "missing-cpuinfo"),
                hwmonRoot: tempDir,
                thermalRoot: Path.Combine(tempDir, "missing-thermal"));

            var (_, tempC, diag, ready) = reader.Read();

            Assert.True(ready);
            Assert.NotNull(tempC);
            Assert.Equal(54.25, tempC!.Value, precision: 2);
            Assert.Contains("coretemp", diag, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void TryParseNvidiaSmiOutput_ParsesValidCsv()
    {
        bool parsed = LinuxGpuMetricsReader.TryParseNvidiaSmiOutput(
            "NVIDIA GeForce RTX 4070, 58\n",
            out string gpuName,
            out double tempC);

        Assert.True(parsed);
        Assert.Equal("NVIDIA GeForce RTX 4070", gpuName);
        Assert.Equal(58.0, tempC, precision: 1);
    }

    [Fact]
    public void SkiaTrayIconRenderer_RendersValidPngWithVisiblePixels()
    {
        byte[] png = SkiaTrayIconRenderer.RenderPngBytes(
            ["68°", "45%"],
            Color.White,
            Color.FromArgb(15, 23, 42));

        Assert.True(png.Length > 100);

        using SKBitmap decoded = SKBitmap.Decode(png);
        Assert.NotNull(decoded);
        Assert.Equal(64, decoded.Width);
        Assert.Equal(64, decoded.Height);

        int whitePixels = 0;
        for (int y = 0; y < decoded.Height; y++)
        {
            for (int x = 0; x < decoded.Width; x++)
            {
                SKColor pixel = decoded.GetPixel(x, y);
                if (pixel.Red > 200 && pixel.Green > 200 && pixel.Blue > 200)
                {
                    whitePixels++;
                }
            }
        }

        Assert.True(whitePixels > 50, $"Expected visible text pixels, got {whitePixels}");
    }

    [Fact]
    public void TrayIconSettings_AlertAndFormatting_WorkOnLinux()
    {
        var snapshot = new HardwareSnapshot(
            CpuName: "Test CPU",
            CpuTemperatureC: 84.6,
            CpuDiagnostic: "ok",
            GpuName: "Test GPU",
            GpuTemperatureC: 61.2,
            GpuDiagnostic: "ok",
            Memory: new MemoryStatus(16_000_000_000, 8_000_000_000, 50.4),
            CapturedAt: DateTimeOffset.UtcNow);

        Assert.True(TrayIconSettings.IsCpuTemperatureAlert(snapshot.CpuTemperatureC));
        Assert.Equal("85°", TrayIconSettings.Default.ResolveCpuEntry(snapshot));
        Assert.Equal(["61°", "50%"], TrayIconSettings.Default.ResolveGpuRamEntries(snapshot));
    }

    [Fact]
    public void LinuxAutostartService_EnableAndDisable_WritesAndRemovesDesktopEntryWithMinimizedFlag()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"pcmonitor-autostart-{Guid.NewGuid():N}");
        string desktopPath = Path.Combine(tempDir, "pcmonitor.desktop");

        try
        {
            var service = new LinuxAutostartService(
                autostartFilePath: desktopPath,
                executablePathResolver: () => "/usr/bin/pcmonitor");

            Assert.False(service.IsEnabled());

            service.SetEnabled(true, startMinimizedToTray: true);
            Assert.True(service.IsEnabled());
            Assert.True(File.Exists(desktopPath));

            string content = File.ReadAllText(desktopPath);
            Assert.Contains("Exec=/usr/bin/pcmonitor --minimized", content, StringComparison.Ordinal);
            Assert.Contains("X-GNOME-Autostart-enabled=true", content, StringComparison.Ordinal);

            service.SetEnabled(false);
            Assert.False(service.IsEnabled());
            Assert.False(File.Exists(desktopPath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("--minimized", true)]
    [InlineData("--tray", true)]
    [InlineData("--hidden", true)]
    [InlineData("-m", true)]
    [InlineData("--other", false)]
    public void ShouldStartMinimized_RecognizesTrayStartupFlags(string flag, bool expected)
    {
        Assert.Equal(expected, App.ShouldStartMinimized([flag]));
    }
}
