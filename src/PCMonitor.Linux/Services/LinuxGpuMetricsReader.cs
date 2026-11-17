using System.Diagnostics;
using System.Globalization;

namespace PCMonitor.Services;

/// <summary>
/// Reads GPU model and temperature on Linux via nvidia-smi (NVIDIA) or
/// /sys/class/hwmon & /sys/class/drm (AMD/Intel/Nouveau).
/// </summary>
public sealed class LinuxGpuMetricsReader
{
    private static readonly string[] GpuHwmonDrivers =
    [
        "amdgpu",
        "radeon",
        "nouveau",
        "i915",
        "xe"
    ];

    private readonly string _hwmonRoot;
    private readonly string _drmRoot;
    private bool _nvidiaSmiMissing;

    public LinuxGpuMetricsReader(string? hwmonRoot = null, string? drmRoot = null)
    {
        _hwmonRoot = string.IsNullOrWhiteSpace(hwmonRoot) ? "/sys/class/hwmon" : hwmonRoot;
        _drmRoot = string.IsNullOrWhiteSpace(drmRoot) ? "/sys/class/drm" : drmRoot;
    }

    public (string GpuName, double? TemperatureC, string? Diagnostic) Read()
    {
        if (!_nvidiaSmiMissing && TryReadNvidiaSmi(out string nvName, out double nvTemp))
        {
            return (nvName, nvTemp, "Sensor: nvidia-smi");
        }

        if (TryReadHwmonGpu(out string hwmonGpuName, out double hwmonTemp, out string hwmonDiag))
        {
            return (hwmonGpuName, hwmonTemp, hwmonDiag);
        }

        string fallbackName = DetectDrmGpuName() ?? "GPU Linux";
        return (fallbackName, null, "Sin sensor térmico GPU expuesto");
    }

    public static bool TryParseNvidiaSmiOutput(string output, out string gpuName, out double temperatureC)
    {
        gpuName = string.Empty;
        temperatureC = 0;

        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        string? firstLine = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return false;
        }

        int lastComma = firstLine.LastIndexOf(',');
        if (lastComma <= 0 || lastComma >= firstLine.Length - 1)
        {
            return false;
        }

        string namePart = firstLine[..lastComma].Trim();
        string tempPart = firstLine[(lastComma + 1)..].Trim();

        if (!double.TryParse(tempPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedTemp)
            || parsedTemp <= 0.0
            || parsedTemp > 130.0)
        {
            return false;
        }

        gpuName = string.IsNullOrWhiteSpace(namePart) ? "NVIDIA GPU" : namePart;
        temperatureC = parsedTemp;
        return true;
    }

    private bool TryReadNvidiaSmi(out string gpuName, out double temperatureC)
    {
        gpuName = string.Empty;
        temperatureC = 0;

        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=name,temperature.gpu --format=csv,noheader,nounits",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            if (!process.Start())
            {
                _nvidiaSmiMissing = true;
                return false;
            }

            string output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(1500))
            {
                try { process.Kill(); } catch { /* ignore */ }
                return false;
            }

            if (process.ExitCode != 0)
            {
                return false;
            }

            return TryParseNvidiaSmiOutput(output, out gpuName, out temperatureC);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            _nvidiaSmiMissing = true;
            return false;
        }
    }

    private bool TryReadHwmonGpu(out string gpuName, out double temperatureC, out string diagnostic)
    {
        gpuName = string.Empty;
        temperatureC = 0;
        diagnostic = string.Empty;

        if (!Directory.Exists(_hwmonRoot))
        {
            return false;
        }

        try
        {
            foreach (string hwmonDir in Directory.EnumerateDirectories(_hwmonRoot))
            {
                string nameFile = Path.Combine(hwmonDir, "name");
                if (!File.Exists(nameFile))
                {
                    continue;
                }

                string driver = File.ReadAllText(nameFile).Trim();
                if (!GpuHwmonDrivers.Contains(driver, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? bestInput = null;
                double bestTemp = 0;
                string bestLabel = "edge";

                foreach (string inputFile in Directory.EnumerateFiles(hwmonDir, "temp*_input"))
                {
                    if (!LinuxCpuMetricsReader.TryReadMillidegrees(inputFile, out double tempC))
                    {
                        continue;
                    }

                    string prefix = Path.GetFileName(inputFile).Replace("_input", string.Empty, StringComparison.Ordinal);
                    string labelPath = Path.Combine(hwmonDir, $"{prefix}_label");
                    string label = File.Exists(labelPath) ? File.ReadAllText(labelPath).Trim() : prefix;

                    if (bestInput is null || label.Equals("edge", StringComparison.OrdinalIgnoreCase))
                    {
                        bestInput = inputFile;
                        bestTemp = tempC;
                        bestLabel = label;

                        if (label.Equals("edge", StringComparison.OrdinalIgnoreCase))
                        {
                            break;
                        }
                    }
                }

                if (bestInput is not null)
                {
                    gpuName = DetectDrmGpuName() ?? FormatDriverName(driver);
                    temperatureC = bestTemp;
                    diagnostic = $"Sensor: hwmon/{driver} ({bestLabel})";
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore unreadable hwmon entries.
        }

        return false;
    }

    private string? DetectDrmGpuName()
    {
        try
        {
            if (!Directory.Exists(_drmRoot))
            {
                return null;
            }

            foreach (string cardDir in Directory.EnumerateDirectories(_drmRoot, "card*"))
            {
                string cardName = Path.GetFileName(cardDir);
                if (cardName.Contains('-', StringComparison.Ordinal))
                {
                    continue;
                }

                string ueventPath = Path.Combine(cardDir, "device", "uevent");
                if (!File.Exists(ueventPath))
                {
                    continue;
                }

                string content = File.ReadAllText(ueventPath);
                string? driver = null;
                string? pciId = null;

                foreach (string line in content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (line.StartsWith("DRIVER=", StringComparison.Ordinal))
                    {
                        driver = line["DRIVER=".Length..];
                    }
                    else if (line.StartsWith("PCI_ID=", StringComparison.Ordinal))
                    {
                        pciId = line["PCI_ID=".Length..];
                    }
                }

                if (!string.IsNullOrWhiteSpace(driver))
                {
                    return pciId is not null
                        ? $"{FormatDriverName(driver)} ({pciId})"
                        : FormatDriverName(driver);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore unreadable DRM entries.
        }

        return null;
    }

    private static string FormatDriverName(string driver) => driver.ToLowerInvariant() switch
    {
        "amdgpu" => "AMD Radeon (amdgpu)",
        "radeon" => "AMD Radeon (radeon)",
        "i915" or "xe" => $"Intel Graphics ({driver})",
        "nouveau" => "NVIDIA (nouveau)",
        "nvidia" => "NVIDIA GPU",
        "vmwgfx" or "virtio_gpu" or "bochs-drm" or "qxl" => $"GPU Virtual ({driver})",
        _ => driver
    };
}
