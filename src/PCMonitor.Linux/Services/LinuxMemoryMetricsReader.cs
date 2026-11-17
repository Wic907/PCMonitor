using System.Globalization;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Reads physical RAM usage on Linux from /proc/meminfo.
/// </summary>
public sealed class LinuxMemoryMetricsReader
{
    private const string DefaultMemInfoPath = "/proc/meminfo";
    private readonly string _memInfoPath;

    public LinuxMemoryMetricsReader(string? memInfoPath = null)
    {
        _memInfoPath = string.IsNullOrWhiteSpace(memInfoPath) ? DefaultMemInfoPath : memInfoPath;
    }

    public MemoryStatus Read()
    {
        try
        {
            if (!File.Exists(_memInfoPath))
            {
                return new MemoryStatus(0, 0, 0);
            }

            string content = File.ReadAllText(_memInfoPath);
            return ParseMemInfo(content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new MemoryStatus(0, 0, 0);
        }
    }

    public static MemoryStatus ParseMemInfo(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return new MemoryStatus(0, 0, 0);
        }

        ulong totalKb = 0;
        ulong? availableKb = null;
        ulong freeKb = 0;
        ulong buffersKb = 0;
        ulong cachedKb = 0;

        using var reader = new StringReader(content);
        while (reader.ReadLine() is { } line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex <= 0)
            {
                continue;
            }

            string key = line[..colonIndex].Trim();
            string rest = line[(colonIndex + 1)..].Trim();

            if (!TryParseKilobytes(rest, out ulong valueKb))
            {
                continue;
            }

            switch (key)
            {
                case "MemTotal":
                    totalKb = valueKb;
                    break;
                case "MemAvailable":
                    availableKb = valueKb;
                    break;
                case "MemFree":
                    freeKb = valueKb;
                    break;
                case "Buffers":
                    buffersKb = valueKb;
                    break;
                case "Cached":
                    cachedKb = valueKb;
                    break;
            }
        }

        if (totalKb == 0)
        {
            return new MemoryStatus(0, 0, 0);
        }

        ulong resolvedAvailableKb = availableKb ?? (freeKb + buffersKb + cachedKb);
        if (resolvedAvailableKb > totalKb)
        {
            resolvedAvailableKb = totalKb;
        }

        ulong totalBytes = totalKb * 1024UL;
        ulong availableBytes = resolvedAvailableKb * 1024UL;
        ulong usedBytes = totalBytes - availableBytes;
        double usedPercent = Math.Clamp((usedBytes / (double)totalBytes) * 100.0, 0.0, 100.0);

        return new MemoryStatus(totalBytes, availableBytes, usedPercent);
    }

    private static bool TryParseKilobytes(string valueText, out ulong kilobytes)
    {
        kilobytes = 0;
        if (string.IsNullOrWhiteSpace(valueText))
        {
            return false;
        }

        int spaceIndex = valueText.IndexOf(' ');
        string numberPart = spaceIndex > 0 ? valueText[..spaceIndex] : valueText;
        return ulong.TryParse(numberPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out kilobytes);
    }
}
