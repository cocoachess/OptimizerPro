namespace OptimizerPro.Core.Models;

/// <summary>A single filesystem rule inside a junk category.</summary>
public sealed class JunkRule
{
    /// <summary>Root directory, may contain environment variables. Never deleted itself.</summary>
    public required string Root { get; init; }

    /// <summary>When true the rule only looks one level deep.</summary>
    public bool TopLevelOnly { get; init; }

    /// <summary>Glob patterns to include (file name only). Empty means "every file".</summary>
    public string[] Include { get; init; } = Array.Empty<string>();

    /// <summary>Glob patterns to skip (file name only).</summary>
    public string[] Exclude { get; init; } = Array.Empty<string>();

    /// <summary>Skip anything older than this. Null means no age filter.</summary>
    public TimeSpan? MinimumAge { get; init; }

    public string? Note { get; init; }
}

/// <summary>
/// A group of disposable files shown to the user as one reviewable card.
/// Every category states plainly what it touches and what it never touches.
/// </summary>
public sealed class JunkCategory
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string WhatItTouches { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Safe;
    public bool RequiresAdmin { get; init; }
    public bool IncludedByDefault { get; init; } = true;
    public required IReadOnlyList<JunkRule> Rules { get; init; }
    public string? Warning { get; init; }
    public string Glyph { get; init; } = "folder";

    /// <summary>Set for categories handled by code instead of filesystem rules (e.g. the Recycle Bin).</summary>
    public string? SpecialHandler { get; init; }
}

/// <summary>Measured result of scanning one junk category. No files are touched by a scan.</summary>
public sealed class JunkScanResult
{
    public required JunkCategory Category { get; init; }
    public long Bytes { get; set; }
    public int FileCount { get; set; }
    public List<string> Warnings { get; } = new();
    public bool SkippedEntirely { get; set; }
    public string? SkipReason { get; set; }
    public bool IsSelected { get; set; }

    public string SizeText => ByteFormatter.Format(Bytes);
    public bool HasContent => FileCount > 0;
}

/// <summary>Result of cleaning one category.</summary>
public sealed class JunkCleanResult
{
    public required string CategoryId { get; init; }
    public required string CategoryName { get; init; }
    public long BytesFreed { get; set; }
    public int FilesDeleted { get; set; }
    public int FilesSkipped { get; set; }
    public List<string> Errors { get; } = new();
    public string? Note { get; set; }

    public string Summary => FilesDeleted == 0 && Errors.Count == 0
        ? "Nothing to remove"
        : $"Removed {FilesDeleted} files · {ByteFormatter.Format(BytesFreed)} recovered";
}
