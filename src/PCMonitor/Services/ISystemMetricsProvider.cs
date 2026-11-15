using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Abstraction for reading hardware temperature and memory metrics.
/// </summary>
public interface ISystemMetricsProvider : IDisposable
{
    bool IsElevated { get; }

    bool IsCpuDriverReady { get; }

    HardwareSnapshot ReadSnapshot();
}
