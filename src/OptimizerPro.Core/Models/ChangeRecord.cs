namespace OptimizerPro.Core.Models;

/// <summary>
/// A recorded change so the user can undo it. Values are captured before an operation is
/// applied and written to a local, append-only log file.
/// </summary>
public sealed class ChangeRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("n");
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public required ChangeKind Kind { get; init; }
    public required string Target { get; init; }
    public required string Description { get; init; }

    /// <summary>Previous value, null when the value/key did not exist before.</summary>
    public string? PreviousValue { get; init; }
    public string? AppliedValue { get; init; }
    public bool Undoable { get; init; } = true;
    public bool Undone { get; set; }
    public string? Note { get; init; }

    public string KindText => Kind switch
    {
        ChangeKind.RegistryValue => "Registry value",
        ChangeKind.ServiceStartupType => "Service start type",
        ChangeKind.StartupApprovedState => "Startup entry",
        ChangeKind.ScheduledTaskState => "Scheduled task",
        ChangeKind.AppxPackageRemoved => "App removed",
        ChangeKind.FilesDeleted => "Files removed",
        ChangeKind.RestorePoint => "Restore point",
        _ => Kind.ToString(),
    };

    public string TimeText => TimestampUtc.ToLocalTime().ToString("g");
}

/// <summary>Persisted, undoable history of everything the application changed.</summary>
public sealed class ChangeJournalState
{
    public List<ChangeRecord> Records { get; set; } = new();
}

/// <summary>Result of undoing a change.</summary>
public sealed record UndoOutcome(bool Success, string Message);
