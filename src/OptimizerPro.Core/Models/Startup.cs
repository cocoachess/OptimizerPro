namespace OptimizerPro.Core.Models;

public enum StartupScope
{
    CurrentUser,
    AllUsers,
}

public enum StartupSource
{
    RegistryRun,
    RegistryRunOnce,
    StartupFolder,
}

/// <summary>
/// One program that starts with Windows. Disabling writes to the same StartupApproved
/// keys Task Manager uses, so the entry itself is never deleted and can be re-enabled.
/// </summary>
public sealed class StartupEntry
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Command { get; init; }
    public required StartupScope Scope { get; init; }
    public required StartupSource Source { get; init; }
    public required string Location { get; init; }
    public string Publisher { get; init; } = string.Empty;
    public string? ExecutablePath { get; init; }
    public bool Enabled { get; set; } = true;
    public bool IsKnown { get; init; }
    public string? Advice { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Caution;
    public bool IncludedByDefault { get; set; }

    public string ScopeText => Scope == StartupScope.CurrentUser ? "Current user" : "All users";
    public string SourceText => Source switch
    {
        StartupSource.RegistryRun => "Registry (Run)",
        StartupSource.RegistryRunOnce => "Registry (RunOnce)",
        _ => "Startup folder",
    };
    public string StateText => Enabled ? "Enabled" : "Disabled";
}

/// <summary>A Windows service that the user may legitimately turn off, with a plain explanation.</summary>
public sealed class ServiceInfo
{
    public required string Name { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required string Category { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Caution;
    public string CurrentStartType { get; set; } = "Unknown";
    public string CurrentState { get; set; } = "Unknown";
    public string? Recommendation { get; init; }
    public string RecommendedStartType { get; init; } = "Disabled";
    public bool IsRunning => CurrentState.Equals("Running", StringComparison.OrdinalIgnoreCase);
    public bool CanChange { get; set; } = true;
    public string? BlockedReason { get; set; }
    public bool IsSelected { get; set; }
}

/// <summary>A scheduled task from the curated optional list.</summary>
public sealed class ScheduledTaskInfo
{
    public required string Path { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Category { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Caution;
    public bool Enabled { get; set; } = true;
    public string? Recommendation { get; init; }
    public bool CanChange { get; set; } = true;
    public string? BlockedReason { get; set; }
    public bool IsSelected { get; set; }
}
