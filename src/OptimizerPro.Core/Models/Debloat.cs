namespace OptimizerPro.Core.Models;

/// <summary>A catalog entry describing a known optional application.</summary>
public sealed class BloatCatalogEntry
{
    /// <summary>Package name as reported by Get-AppxPackage, or a prefix ending with '*'.</summary>
    public required string Package { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Safe;

    /// <summary>What still works after removal, so the user can decide with confidence.</summary>
    public string? AfterRemoval { get; init; }
    public string? Publisher { get; init; }
    public bool IncludedByDefault { get; init; }
}

/// <summary>An application installed for the current user, matched against the catalog.</summary>
public sealed class InstalledApp
{
    public required string PackageName { get; init; }
    public required string PackageFullName { get; init; }
    public required string PackageFamilyName { get; init; }
    public required string DisplayName { get; init; }
    public string Publisher { get; init; } = string.Empty;
    public string Category { get; init; } = "Other";
    public string Description { get; init; } = string.Empty;
    public string? AfterRemoval { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Caution;
    public bool IsFramework { get; init; }
    public bool IsNonRemovable { get; init; }
    public bool IsKnown { get; init; }
    public bool IncludedByDefault { get; init; }
    public long EstimatedSizeBytes { get; set; }

    /// <summary>Blocked either because Windows protects it or because our catalog marks it protected.</summary>
    public bool IsRemovalAllowed { get; set; } = true;
    public string? BlockedReason { get; set; }
    public bool IsSelected { get; set; }
    public bool IsRemoved { get; set; }

    public string SizeText => EstimatedSizeBytes <= 0 ? "—" : ByteFormatter.Format(EstimatedSizeBytes);
}

public sealed class DebloatScanResult
{
    public List<InstalledApp> Apps { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Succeeded { get; set; }
    public string? Error { get; set; }
}
