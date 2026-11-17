using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Cross-platform Linux implementation of <see cref="ISystemMetricsProvider"/>
/// reading CPU, GPU, and RAM metrics from Linux kernel interfaces.
/// </summary>
public sealed class LinuxSystemMetricsProvider : ISystemMetricsProvider
{
    private readonly LinuxCpuMetricsReader _cpuReader = new();
    private readonly LinuxGpuMetricsReader _gpuReader = new();
    private readonly LinuxMemoryMetricsReader _memoryReader = new();

    public bool IsElevated => Environment.IsPrivilegedProcess;

    public bool IsCpuDriverReady { get; private set; }

    public HardwareSnapshot ReadSnapshot()
    {
        var (cpuName, cpuTempC, cpuDiag, cpuReady) = _cpuReader.Read();
        IsCpuDriverReady = cpuReady;

        var (gpuName, gpuTempC, gpuDiag) = _gpuReader.Read();
        MemoryStatus memory = _memoryReader.Read();

        return new HardwareSnapshot(
            CpuName: cpuName,
            CpuTemperatureC: cpuTempC,
            CpuDiagnostic: cpuDiag,
            GpuName: gpuName,
            GpuTemperatureC: gpuTempC,
            GpuDiagnostic: gpuDiag,
            Memory: memory,
            CapturedAt: DateTimeOffset.Now);
    }

    public void Dispose()
    {
        // No unmanaged handles to release on Linux.
    }
}
