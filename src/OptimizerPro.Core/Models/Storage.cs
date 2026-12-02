namespace OptimizerPro.Core.Models;

/// <summary>A node in the disk usage tree.</summary>
public sealed class StorageNode
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public long Bytes { get; set; }
    public bool IsDirectory { get; init; }
    public int FileCount { get; set; }
    public bool AccessDenied { get; set; }
    public List<StorageNode> Children { get; } = new();

    public string SizeText => ByteFormatter.Format(Bytes);
}

/// <summary>A large file found during analysis.</summary>
public sealed class LargeFile
{
    public required string Path { get; init; }
    public long Bytes { get; init; }
    public DateTime LastWrite { get; init; }
    public bool IsJunkCandidate { get; init; }

    public string Name => System.IO.Path.GetFileName(Path);
    public string Directory => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;
    public string SizeText => ByteFormatter.Format(Bytes);
    public string AgeText
    {
        get
        {
            var age = DateTime.Now - LastWrite;
            if (age.TotalDays >= 365) return $"{age.TotalDays / 365:0} yr old";
            if (age.TotalDays >= 60) return $"{age.TotalDays / 30:0} mo old";
            if (age.TotalDays >= 2) return $"{age.TotalDays:0} days old";
            if (age.TotalHours >= 2) return $"{age.TotalHours:0} h old";
            return "recent";
        }
    }
}

public sealed class DriveOverview
{
    public required string Name { get; init; }
    public required string Label { get; init; }
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public long UsedBytes => TotalBytes - FreeBytes;
    public double UsedPercent => Percent.Of(UsedBytes, TotalBytes);
    public bool IsLowOnSpace => TotalBytes > 0 && FreeBytes < TotalBytes * 0.1;
    public string FreeText => ByteFormatter.Format(FreeBytes) + " free";
    public string TotalText => ByteFormatter.Format(TotalBytes);
    public string UsageText => $"{UsedPercent:0}% used";
}

/// <summary>Physical media information used to pick the right storage maintenance action.</summary>
public sealed record DiskMediaInfo(string Drive, string MediaType, bool IsSolidState)
{
    /// <summary>The Windows-native action appropriate for this media type.</summary>
    public string RecommendedAction => IsSolidState ? "ReTrim (SSD optimisation)" : "Defragmentation";
}

public sealed class StorageAnalysisResult
{
    public required string RootPath { get; init; }
    public List<StorageNode> TopLevel { get; } = new();
    public List<LargeFile> LargeFiles { get; } = new();
    public List<string> Warnings { get; } = new();
    public long TotalExamined { get; set; }
    public int FilesExamined { get; set; }
    public bool Cancelled { get; set; }
}
