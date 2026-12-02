using System.Runtime.InteropServices;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using Microsoft.Win32;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Cheap system readings. CPU comes from GetSystemTimes deltas, memory from
/// GlobalMemoryStatusEx and disk space from DriveInfo: no WMI, no performance counters,
/// no background threads. The UI calls <see cref="Sample"/> on a timer and nothing runs
/// while the window is hidden.
/// </summary>
public sealed class SystemMonitor
{
    private readonly string _systemDriveRoot;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrevious;
    private int _tickCounter;
    private int _cachedProcessCount;
    private double _cachedMemoryPercent;
    private long _cachedMemoryUsed;
    private long _cachedMemoryTotal;

    public SystemMonitor()
    {
        _systemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "/";
        if (!OperatingSystem.IsWindows() && !Directory.Exists(_systemDriveRoot))
        {
            _systemDriveRoot = "/";
        }
    }

    /// <summary>Takes one reading. Very cheap: a few syscalls plus one DriveInfo query.</summary>
    public SystemSnapshot Sample()
    {
        double cpu = OperatingSystem.IsWindows() ? SampleCpuWindows() : SampleCpuUnix();
        if (OperatingSystem.IsWindows())
        {
            SampleMemoryWindows();
        }
        else
        {
            SampleMemoryUnix();
        }

        if (_tickCounter++ % 4 == 0)
        {
            _cachedProcessCount = SafeProcessCount();
        }

        long free = 0, total = 0;
        try
        {
            var drive = new DriveInfo(_systemDriveRoot);
            if (drive.IsReady)
            {
                free = drive.AvailableFreeSpace;
                total = drive.TotalSize;
            }
        }
        catch
        {
            // Removable or unavailable volume.
        }

        return new SystemSnapshot
        {
            CpuPercent = Math.Clamp(cpu, 0, 100),
            MemoryPercent = _cachedMemoryPercent,
            MemoryUsedBytes = _cachedMemoryUsed,
            MemoryTotalBytes = _cachedMemoryTotal,
            DiskFreeBytes = free,
            DiskTotalBytes = total,
            DiskUsagePercent = Percent.Of(total - free, total),
            ProcessCount = _cachedProcessCount,
        };
    }

    private static int SafeProcessCount()
    {
        try
        {
            return System.Diagnostics.Process.GetProcesses().Length;
        }
        catch
        {
            return 0;
        }
    }

    private double SampleCpuWindows()
    {
        if (!NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return 0;
        }

        ulong idleTicks = idle.ToUInt64;
        ulong kernelTicks = kernel.ToUInt64;
        ulong userTicks = user.ToUInt64;

        if (!_hasPrevious)
        {
            _prevIdle = idleTicks;
            _prevKernel = kernelTicks;
            _prevUser = userTicks;
            _hasPrevious = true;
            return 0;
        }

        ulong idleDelta = idleTicks - _prevIdle;
        ulong kernelDelta = kernelTicks - _prevKernel;
        ulong userDelta = userTicks - _prevUser;

        _prevIdle = idleTicks;
        _prevKernel = kernelTicks;
        _prevUser = userTicks;

        ulong total = kernelDelta + userDelta;
        if (total == 0) return 0;

        // Kernel time includes idle time.
        return (1.0 - (double)idleDelta / total) * 100.0;
    }

    private void SampleMemoryWindows()
    {
        var status = new NativeMethods.MemoryStatusEx();
        if (NativeMethods.GlobalMemoryStatusEx(status))
        {
            _cachedMemoryTotal = (long)status.TotalPhysical;
            _cachedMemoryUsed = (long)(status.TotalPhysical - status.AvailablePhysical);
            _cachedMemoryPercent = status.MemoryLoad;
        }
    }

    private double SampleCpuUnix()
    {
        try
        {
            var line = File.ReadLines("/proc/stat").FirstOrDefault();
            if (line == null) return 0;
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => ulong.TryParse(p, out var v) ? v : 0).ToArray();
            if (parts.Length < 4) return 0;

            ulong idle = parts[3] + (parts.Length > 4 ? parts[4] : 0);
            ulong total = parts.Aggregate(0UL, (a, b) => a + b);

            if (!_hasPrevious)
            {
                _prevIdle = idle;
                _prevKernel = total;
                _hasPrevious = true;
                return 0;
            }

            ulong idleDelta = idle - _prevIdle;
            ulong totalDelta = total - _prevKernel;
            _prevIdle = idle;
            _prevKernel = total;

            return totalDelta == 0 ? 0 : (1.0 - (double)idleDelta / totalDelta) * 100.0;
        }
        catch
        {
            return 0;
        }
    }

    private void SampleMemoryUnix()
    {
        try
        {
            long total = 0, available = 0;
            foreach (var line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                {
                    total = ParseKb(line) * 1024;
                }
                else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                {
                    available = ParseKb(line) * 1024;
                }
            }

            if (total <= 0) return;
            _cachedMemoryTotal = total;
            _cachedMemoryUsed = total - available;
            _cachedMemoryPercent = Percent.Of(total - available, total);
        }
        catch
        {
            // Leave the previous reading in place.
        }
    }

    private static long ParseKb(string line)
    {
        var digits = new string(line.Where(c => char.IsDigit(c) || c == ' ').ToArray()).Trim();
        var first = digits.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return long.TryParse(first, out var value) ? value : 0;
    }

    /// <summary>Static machine facts. Read once at startup.</summary>
    public static DeviceInfo DescribeMachine()
    {
        var os = "Unknown";
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                var product = key?.GetValue("ProductName")?.ToString() ?? "Windows";
                var display = key?.GetValue("DisplayVersion")?.ToString();
                var build = key?.GetValue("CurrentBuildNumber")?.ToString();
                var is11 = int.TryParse(build, out var buildNumber) && buildNumber >= 22000;
                os = is11 ? "Windows 11" : product;
                if (!string.IsNullOrEmpty(display)) os += $" · {display}";
                if (!string.IsNullOrEmpty(build)) os += $" (build {build})";
            }
            catch
            {
                os = "Windows";
            }
        }
        else
        {
            try
            {
                var release = "/etc/os-release";
                if (File.Exists(release))
                {
                    var name = File.ReadLines(release)
                        .FirstOrDefault(l => l.StartsWith("PRETTY_NAME=", StringComparison.Ordinal));
                    if (name != null) os = name[(name.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim('"');
                }
            }
            catch
            {
                // Non-critical.
            }
        }

        return new DeviceInfo
        {
            OperatingSystem = os,
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
            MachineName = Environment.MachineName,
            IsElevated = Elevation.IsAdministrator,
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            LogicalProcessors = Environment.ProcessorCount,
        };
    }
}
