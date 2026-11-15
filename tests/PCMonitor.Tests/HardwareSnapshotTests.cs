using PCMonitor.Models;
using Xunit;

namespace PCMonitor.Tests;

public sealed class HardwareSnapshotTests
{
    [Theory]
    [InlineData(null, MetricLevel.Unavailable)]
    [InlineData(double.NaN, MetricLevel.Unavailable)]
    [InlineData(42.5, MetricLevel.Normal)]
    [InlineData(65.0, MetricLevel.Warm)]
    [InlineData(82.0, MetricLevel.Hot)]
    public void ClassifyTemperature_MapsThresholdsAccurately(double? tempC, MetricLevel expected)
    {
        Assert.Equal(expected, HardwareSnapshot.ClassifyTemperature(tempC));
    }

    [Theory]
    [InlineData(-1.0, MetricLevel.Unavailable)]
    [InlineData(45.0, MetricLevel.Normal)]
    [InlineData(70.0, MetricLevel.Warm)]
    [InlineData(88.0, MetricLevel.Hot)]
    public void ClassifyMemoryUsage_MapsThresholdsAccurately(double percent, MetricLevel expected)
    {
        Assert.Equal(expected, HardwareSnapshot.ClassifyMemoryUsage(percent));
    }

    [Fact]
    public void FormatTemperature_HandlesMissingAndPresentValues()
    {
        Assert.Equal("-- °C", HardwareSnapshot.FormatTemperature(null));
        Assert.Equal("54.3 °C", HardwareSnapshot.FormatTemperature(54.26));
    }
}
