using System.Security.Principal;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Reads CPU and GPU temperatures via LibreHardwareMonitorLib (PawnIO) and RAM via Win32 GlobalMemoryStatusEx.
/// </summary>
public sealed class LibreHardwareMetricsProvider : ISystemMetricsProvider
{
    private static readonly string[] PreferredCpuSensorNames =
    [
        "Core (Tctl/Tdie)",
        "Tctl/Tdie",
        "CPU Package",
        "Package",
        "Core Average",
        "Core Max"
    ];

    private static readonly string[] PreferredGpuSensorNames =
    [
        "GPU Core",
        "GPU VR SoC",
        "GPU Hot Spot",
        "Hot Spot"
    ];

    private readonly Computer _computer;
    private readonly MemoryMetricsReader _memoryReader;
    private readonly bool _isElevated;
    private bool _disposed;

    public LibreHardwareMetricsProvider()
    {
        _isElevated = CheckCurrentProcessElevated();
        _memoryReader = new MemoryMetricsReader();
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = false,
            IsMotherboardEnabled = false,
            IsControllerEnabled = false,
            IsNetworkEnabled = false,
            IsStorageEnabled = false
        };
        _computer.Open();
    }

    public bool IsElevated => _isElevated;

    public bool IsCpuDriverReady => PawnIo.IsInstalled;

    public HardwareSnapshot ReadSnapshot()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        MemoryStatus memory = _memoryReader.Read();
        bool driverReady = IsCpuDriverReady;

        var (cpuName, rawCpuTemp, cpuMissingHint) = ReadHardwareTemperature(
            IsCpuHardware,
            PreferredCpuSensorNames,
            "CPU",
            missingSensorHint: BuildCpuDiagnostic(driverReady, _isElevated));

        var (cpuTemp, cpuDiagnostic) = NormalizeCpuReading(rawCpuTemp, driverReady, _isElevated, cpuMissingHint);

        var (gpuName, gpuTemp, gpuDiagnostic) = ReadHardwareTemperature(
            IsGpuHardware,
            PreferredGpuSensorNames,
            "GPU",
            missingSensorHint: "No se detectó sensor térmico de GPU.");

        return new HardwareSnapshot(
            CpuName: cpuName,
            CpuTemperatureC: cpuTemp,
            CpuDiagnostic: cpuDiagnostic,
            GpuName: gpuName,
            GpuTemperatureC: gpuTemp,
            GpuDiagnostic: gpuDiagnostic,
            Memory: memory,
            CapturedAt: DateTimeOffset.Now);
    }

    public static (double? TemperatureC, string? Diagnostic) NormalizeCpuReading(
        double? rawTemperatureC,
        bool isDriverInstalled,
        bool isElevated,
        string? existingDiagnostic = null)
    {
        // LibreHardwareMonitor reports 0 on AMD Zen when PawnIO/SMU access is unavailable.
        if (rawTemperatureC is null || rawTemperatureC.Value <= 0.0)
        {
            return (null, existingDiagnostic ?? BuildCpuDiagnostic(isDriverInstalled, isElevated));
        }

        return (rawTemperatureC, null);
    }

    public static string BuildCpuDiagnostic(bool isDriverInstalled, bool isElevated)
    {
        if (!isDriverInstalled)
        {
            return "Falta el driver seguro PawnIO para leer la temperatura de la CPU.";
        }

        return isElevated
            ? "No se detectó sensor térmico de CPU."
            : "Ejecuta como Administrador para leer el sensor de CPU con PawnIO.";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _computer.Close();
    }

    private (string Name, double? TemperatureC, string? Diagnostic) ReadHardwareTemperature(
        Func<IHardware, bool> predicate,
        IReadOnlyList<string> preferredSensorNames,
        string fallbackLabel,
        string missingSensorHint)
    {
        IHardware? hardware = _computer.Hardware.FirstOrDefault(predicate);
        if (hardware is null)
        {
            return ($"{fallbackLabel} no detectada", null, $"No se encontró hardware de tipo {fallbackLabel}.");
        }

        UpdateHardwareTree(hardware);

        ISensor[] tempSensors = CollectTemperatureSensors(hardware)
            .Where(s => s.Value.HasValue && !float.IsNaN(s.Value.Value))
            .ToArray();

        if (tempSensors.Length == 0)
        {
            return (hardware.Name, null, missingSensorHint);
        }

        ISensor selected = SelectPreferredSensor(tempSensors, preferredSensorNames);
        return (hardware.Name, Math.Round((double)selected.Value!.Value, 1), null);
    }

    private static void UpdateHardwareTree(IHardware hardware)
    {
        hardware.Update();
        foreach (IHardware subHardware in hardware.SubHardware)
        {
            subHardware.Update();
        }
    }

    private static IEnumerable<ISensor> CollectTemperatureSensors(IHardware hardware)
    {
        foreach (ISensor sensor in hardware.Sensors)
        {
            if (sensor.SensorType == SensorType.Temperature)
            {
                yield return sensor;
            }
        }

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            foreach (ISensor sensor in subHardware.Sensors)
            {
                if (sensor.SensorType == SensorType.Temperature)
                {
                    yield return sensor;
                }
            }
        }
    }

    private static ISensor SelectPreferredSensor(
        IReadOnlyList<ISensor> sensors,
        IReadOnlyList<string> preferredNames)
    {
        foreach (string preferred in preferredNames)
        {
            ISensor? exact = sensors.FirstOrDefault(
                s => string.Equals(s.Name, preferred, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return exact;
            }
        }

        return sensors[0];
    }

    private static bool IsCpuHardware(IHardware hardware) =>
        hardware.HardwareType == HardwareType.Cpu;

    private static bool IsGpuHardware(IHardware hardware) =>
        hardware.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel;

    private static bool CheckCurrentProcessElevated()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
