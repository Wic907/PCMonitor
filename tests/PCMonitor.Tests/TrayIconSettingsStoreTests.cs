using System.Drawing;
using PCMonitor.Models;
using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class TrayIconSettingsStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pcmonitor-test-{Guid.NewGuid():N}");

    [Fact]
    public void Load_ReturnsDefaultWhenFileMissingOrCorrupt()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        var store = new TrayIconSettingsStore(path);

        Assert.Equal(TrayIconSettings.Default, store.Load());

        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(path, "{ not valid json");

        Assert.Equal(TrayIconSettings.Default, store.Load());
    }

    [Fact]
    public void SaveAndLoad_PreservesSelectedMetricsAndCustomColors()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        var store = new TrayIconSettingsStore(path);
        var expected = new TrayIconSettings(
            ShowCpu: true,
            ShowGpu: false,
            ShowRam: true,
            TextColorArgb: Color.Cyan.ToArgb(),
            BackgroundColorArgb: Color.Black.ToArgb(),
            UseThermalBackground: false);

        store.Save(expected);
        TrayIconSettings loaded = store.Load();

        Assert.Equal(expected, loaded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
