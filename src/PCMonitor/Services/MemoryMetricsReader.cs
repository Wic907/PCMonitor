using System.ComponentModel;
using System.Runtime.InteropServices;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Reads physical memory metrics directly via Win32 GlobalMemoryStatusEx,
/// matching the mechanism observed in Core Temp's memory reader.
/// </summary>
public sealed class MemoryMetricsReader
{
    public MemoryStatus Read()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (!GlobalMemoryStatusEx(ref status))
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new Win32Exception(errorCode, $"GlobalMemoryStatusEx failed with Win32 error {errorCode}.");
        }

        double usedPercent = status.TotalPhys > 0
            ? (double)(status.TotalPhys - status.AvailPhys) * 100.0 / status.TotalPhys
            : 0.0;

        return new MemoryStatus(
            TotalBytes: status.TotalPhys,
            AvailableBytes: status.AvailPhys,
            UsedPercent: Math.Clamp(usedPercent, 0.0, 100.0));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
