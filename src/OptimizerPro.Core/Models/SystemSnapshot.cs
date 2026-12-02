namespace OptimizerPro.Core.Models;

/// <summary>A lightweight, cheap-to-produce system reading. Never triggers WMI queries.</summary>
public sealed record SystemSnapshot
{
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public double CpuPercent { get; init; }
    public double MemoryPercent { get; init; }
    public long MemoryUsedBytes { get; init; }
    public long MemoryTotalBytes { get; init; }
    public double DiskUsagePercent { get; init; }
    public long DiskFreeBytes { get; init; }
    public long DiskTotalBytes { get; init; }
    public int ProcessCount { get; init; }
    public bool IsAvailable { get; init; } = true;

    /// <summary>0-1 forms used by the ASCII bars.</summary>
    public double CpuFraction => Math.Clamp(CpuPercent / 100d, 0d, 1d);
    public double MemoryFraction => Math.Clamp(MemoryPercent / 100d, 0d, 1d);
    public double DiskFraction => Math.Clamp(DiskUsagePercent / 100d, 0d, 1d);

    public string CpuText => IsAvailable ? $"{CpuPercent:0}%" : "—";
    public string MemoryText => IsAvailable ? $"{MemoryPercent:0}%" : "—";
    public string MemoryDetail => IsAvailable
        ? $"{ByteFormatter.Format(MemoryUsedBytes)} of {ByteFormatter.Format(MemoryTotalBytes)}"
        : "Unavailable";
    public string DiskText => $"{DiskUsagePercent:0}%";
    public string DiskDetail => $"{ByteFormatter.Format(DiskFreeBytes)} free of {ByteFormatter.Format(DiskTotalBytes)}";
}

/// <summary>Static facts about the machine, shown once on the dashboard.</summary>
public sealed record DeviceInfo
{
    public string OperatingSystem { get; init; } = "Unknown";
    public string Architecture { get; init; } = "Unknown";
    public string MachineName { get; init; } = "Unknown";
    public bool IsElevated { get; init; }
    public TimeSpan Uptime { get; init; }
    public int LogicalProcessors { get; init; }
    public string SupportStatus => OperatingSystem.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)
        ? "Optimised for Windows 11"
        : OperatingSystem;
}
