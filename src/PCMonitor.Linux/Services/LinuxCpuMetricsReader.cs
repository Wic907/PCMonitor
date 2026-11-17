using System.Globalization;

namespace PCMonitor.Services;

/// <summary>
/// Reads CPU model name and package/core temperature on Linux via /proc/cpuinfo,
/// /sys/class/hwmon, and /sys/class/thermal.
/// </summary>
public sealed class LinuxCpuMetricsReader
{
    private static readonly string[] PreferredHwmonNames =
    [
        "coretemp",
        "k10temp",
        "zenpower",
        "fam15h_power",
        "x86_pkg_temp",
        "cpu_thermal",
        "thinkpad",
        "dell_smm",
        "asus-ec-sensors",
        "nct6775",
        "it87",
        "acpitz"
    ];

    private static readonly string[] PreferredLabelKeywords =
    [
        "package id 0",
        "tctl",
        "tdie",
        "cpu",
        "core 0",
        "package"
    ];

    private static readonly string[] PreferredThermalZoneTypes =
    [
        "x86_pkg_temp",
        "cpu-thermal",
        "cpu_thermal",
        "tcpu",
        "acpitz"
    ];

    private readonly string _cpuInfoPath;
    private readonly string _hwmonRoot;
    private readonly string _thermalRoot;
    private string? _cachedCpuName;

    public LinuxCpuMetricsReader(
        string? cpuInfoPath = null,
        string? hwmonRoot = null,
        string? thermalRoot = null)
    {
        _cpuInfoPath = string.IsNullOrWhiteSpace(cpuInfoPath) ? "/proc/cpuinfo" : cpuInfoPath;
        _hwmonRoot = string.IsNullOrWhiteSpace(hwmonRoot) ? "/sys/class/hwmon" : hwmonRoot;
        _thermalRoot = string.IsNullOrWhiteSpace(thermalRoot) ? "/sys/class/thermal" : thermalRoot;
    }

    public (string CpuName, double? TemperatureC, string? Diagnostic, bool SensorReady) Read()
    {
        string cpuName = GetCpuName();

        if (TryReadFromHwmon(out double hwmonTemp, out string hwmonDiag))
        {
            return (cpuName, hwmonTemp, hwmonDiag, true);
        }

        if (TryReadFromThermalZones(out double zoneTemp, out string zoneDiag))
        {
            return (cpuName, zoneTemp, zoneDiag, true);
        }

        return (cpuName, null, "Sin sensor térmico CPU expuesto (hwmon/thermal_zone)", false);
    }

    public string GetCpuName()
    {
        if (!string.IsNullOrWhiteSpace(_cachedCpuName))
        {
            return _cachedCpuName;
        }

        try
        {
            if (File.Exists(_cpuInfoPath))
            {
                string parsed = ParseCpuName(File.ReadAllText(_cpuInfoPath));
                _cachedCpuName = parsed;
                return parsed;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall back to default label.
        }

        return "CPU Linux";
    }

    public static string ParseCpuName(string cpuInfoContent)
    {
        if (string.IsNullOrWhiteSpace(cpuInfoContent))
        {
            return "CPU Linux";
        }

        string? hardware = null;
        string? processorLabel = null;

        using var reader = new StringReader(cpuInfoContent);
        while (reader.ReadLine() is { } line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex <= 0)
            {
                continue;
            }

            string key = line[..colonIndex].Trim();
            string value = line[(colonIndex + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (key.Equals("model name", StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }

            if (key.Equals("Hardware", StringComparison.OrdinalIgnoreCase))
            {
                hardware ??= value;
            }
            else if (key.Equals("Processor", StringComparison.OrdinalIgnoreCase) && !int.TryParse(value, out _))
            {
                processorLabel ??= value;
            }
        }

        return hardware ?? processorLabel ?? "CPU Linux";
    }

    private bool TryReadFromHwmon(out double temperatureC, out string diagnostic)
    {
        temperatureC = 0;
        diagnostic = string.Empty;

        if (!Directory.Exists(_hwmonRoot))
        {
            return false;
        }

        try
        {
            var candidates = new List<(int Priority, string Name, string Label, double Temp)>();
            foreach (string hwmonDir in Directory.EnumerateDirectories(_hwmonRoot))
            {
                string nameFile = Path.Combine(hwmonDir, "name");
                string hwmonName = SafeReadTrimmed(nameFile) ?? Path.GetFileName(hwmonDir);

                int driverPriority = ResolveDriverPriority(hwmonName);
                if (driverPriority == int.MaxValue)
                {
                    // Skip known GPU-only drivers so we don't confuse GPU temp with CPU temp.
                    if (IsKnownGpuDriver(hwmonName))
                    {
                        continue;
                    }

                    driverPriority = 100;
                }

                foreach (string inputFile in Directory.EnumerateFiles(hwmonDir, "temp*_input"))
                {
                    if (!TryReadMillidegrees(inputFile, out double tempC))
                    {
                        continue;
                    }

                    string prefix = Path.GetFileName(inputFile).Replace("_input", string.Empty, StringComparison.Ordinal);
                    string labelPath = Path.Combine(hwmonDir, $"{prefix}_label");
                    string label = SafeReadTrimmed(labelPath) ?? prefix;
                    int labelBonus = ResolveLabelPriority(label);

                    candidates.Add(((driverPriority * 20) + labelBonus, hwmonName, label, tempC));
                }
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            var best = candidates.OrderBy(c => c.Priority).First();
            temperatureC = best.Temp;
            diagnostic = $"Sensor: hwmon/{best.Name} ({best.Label})";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool TryReadFromThermalZones(out double temperatureC, out string diagnostic)
    {
        temperatureC = 0;
        diagnostic = string.Empty;

        if (!Directory.Exists(_thermalRoot))
        {
            return false;
        }

        try
        {
            var candidates = new List<(int Priority, string Type, double Temp)>();
            foreach (string zoneDir in Directory.EnumerateDirectories(_thermalRoot, "thermal_zone*"))
            {
                string tempFile = Path.Combine(zoneDir, "temp");
                if (!TryReadMillidegrees(tempFile, out double tempC))
                {
                    continue;
                }

                string typeFile = Path.Combine(zoneDir, "type");
                string zoneType = SafeReadTrimmed(typeFile) ?? Path.GetFileName(zoneDir);
                int priority = ResolveThermalZonePriority(zoneType);
                candidates.Add((priority, zoneType, tempC));
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            var best = candidates.OrderBy(c => c.Priority).First();
            temperatureC = best.Temp;
            diagnostic = $"Sensor: thermal_zone ({best.Type})";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static int ResolveDriverPriority(string hwmonName)
    {
        for (int i = 0; i < PreferredHwmonNames.Length; i++)
        {
            if (hwmonName.Contains(PreferredHwmonNames[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private static bool IsKnownGpuDriver(string hwmonName) =>
        hwmonName.Equals("amdgpu", StringComparison.OrdinalIgnoreCase)
        || hwmonName.Equals("radeon", StringComparison.OrdinalIgnoreCase)
        || hwmonName.Equals("nouveau", StringComparison.OrdinalIgnoreCase)
        || hwmonName.Equals("i915", StringComparison.OrdinalIgnoreCase)
        || hwmonName.Equals("xe", StringComparison.OrdinalIgnoreCase);

    private static int ResolveLabelPriority(string label)
    {
        for (int i = 0; i < PreferredLabelKeywords.Length; i++)
        {
            if (label.Contains(PreferredLabelKeywords[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return PreferredLabelKeywords.Length;
    }

    private static int ResolveThermalZonePriority(string zoneType)
    {
        for (int i = 0; i < PreferredThermalZoneTypes.Length; i++)
        {
            if (zoneType.Contains(PreferredThermalZoneTypes[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return PreferredThermalZoneTypes.Length;
    }

    internal static bool TryReadMillidegrees(string path, out double temperatureC)
    {
        temperatureC = 0;
        string? raw = SafeReadTrimmed(path);
        if (string.IsNullOrWhiteSpace(raw)
            || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long milliC))
        {
            return false;
        }

        double celsius = milliC / 1000.0;
        if (celsius <= 0.0 || celsius > 130.0)
        {
            return false;
        }

        temperatureC = celsius;
        return true;
    }

    private static string? SafeReadTrimmed(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
