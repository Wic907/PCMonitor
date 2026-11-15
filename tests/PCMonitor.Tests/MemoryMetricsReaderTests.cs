using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class MemoryMetricsReaderTests
{
    [Fact]
    public void Read_ReturnsConsistentPhysicalMemoryBounds()
    {
        var reader = new MemoryMetricsReader();

        var status = reader.Read();

        Assert.True(status.TotalBytes > 0);
        Assert.True(status.AvailableBytes <= status.TotalBytes);
        Assert.Equal(status.TotalBytes - status.AvailableBytes, status.UsedBytes);
        Assert.InRange(status.UsedPercent, 0.0, 100.0);
        Assert.True(status.TotalGigabytes > 0.0);
    }
}
