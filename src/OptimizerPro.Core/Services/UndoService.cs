using System.Text;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;
using Microsoft.Win32;

namespace OptimizerPro.Core.Services;

/// <summary>Reverses a journaled change. Anything that cannot be reversed says so plainly.</summary>
public sealed class UndoService
{
    private readonly IProcessRunner _runner;
    private readonly ChangeJournal _journal;

    public UndoService(IProcessRunner runner, ChangeJournal journal)
    {
        _runner = runner;
        _journal = journal;
    }

    public async Task<UndoOutcome> UndoAsync(ChangeRecord record, CancellationToken cancellationToken = default)
    {
        if (record.Undone) return new UndoOutcome(false, "This change has already been undone.");

        UndoOutcome outcome = record.Kind switch
        {
            ChangeKind.ServiceStartupType => await UndoServiceStartTypeAsync(record, cancellationToken).ConfigureAwait(false),
            ChangeKind.StartupApprovedState => UndoStartupState(record),
            ChangeKind.ScheduledTaskState => await UndoTaskAsync(record, cancellationToken).ConfigureAwait(false),
            ChangeKind.RegistryValue => UndoRegistryValue(record),
            _ => new UndoOutcome(false, UnsupportedReason(record)),
        };

        if (outcome.Success)
        {
            await _journal.MarkUndoneAsync(record.Id, cancellationToken).ConfigureAwait(false);
        }

        return outcome;
    }

    private static string UnsupportedReason(ChangeRecord record) => record.Kind switch
    {
        ChangeKind.AppxPackageRemoved =>
            "Removed applications cannot be restored automatically. Reinstall it from the Microsoft Store if needed.",
        ChangeKind.FilesDeleted =>
            "Deleted files cannot be restored by this application.",
        ChangeKind.RestorePoint =>
            "Use System Restore from Windows search to return to the checkpoint.",
        _ => "This change cannot be undone automatically.",
    };

    private async Task<UndoOutcome> UndoServiceStartTypeAsync(ChangeRecord record, CancellationToken cancellationToken)
    {
        if (!Elevation.IsAdministrator) return new UndoOutcome(false, "Undoing this needs administrator rights.");

        var previous = record.PreviousValue?.ToLowerInvariant() switch
        {
            "automatic" => "auto",
            "manual" => "manual",
            "disabled" => "disabled",
            "auto" or "manual" or "disabled" => record.PreviousValue!.ToLowerInvariant(),
            _ => null,
        };

        if (previous == null) return new UndoOutcome(false, "The original start type was not recorded.");

        var run = await _runner.RunAsync("sc.exe", new[] { "config", record.Target, "start=", previous }, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        return run.Success
            ? new UndoOutcome(true, $"{record.Target} restored to {record.PreviousValue}.")
            : new UndoOutcome(false, "Windows refused the change: " + run.Combined);
    }

    private static UndoOutcome UndoStartupState(ChangeRecord record)
    {
        var parts = record.Target.Split("||", StringSplitOptions.None);
        if (parts.Length != 2) return new UndoOutcome(false, "The recorded startup entry is not readable.");

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(parts[0], writable: true);
            if (key == null) return new UndoOutcome(false, "The startup approval key no longer exists.");

            if (record.PreviousValue == null)
            {
                key.DeleteValue(parts[1], throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(parts[1], Convert.FromBase64String(record.PreviousValue), RegistryValueKind.Binary);
            }

            return new UndoOutcome(true, "Startup entry restored.");
        }
        catch (Exception ex)
        {
            return new UndoOutcome(false, ex.Message);
        }
    }

    private async Task<UndoOutcome> UndoTaskAsync(ChangeRecord record, CancellationToken cancellationToken)
    {
        var wasEnabled = record.PreviousValue?.Equals("Enabled", StringComparison.OrdinalIgnoreCase) ?? true;
        var action = wasEnabled ? "/enable" : "/disable";

        var run = await _runner.RunAsync("schtasks.exe", new[] { "/change", "/tn", record.Target, action }, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        return run.Success
            ? new UndoOutcome(true, "Scheduled task restored.")
            : new UndoOutcome(false, "Windows refused the change: " + run.Combined);
    }

    private static UndoOutcome UndoRegistryValue(ChangeRecord record)
    {
        var parts = record.Target.Split("||", StringSplitOptions.None);
        if (parts.Length != 3) return new UndoOutcome(false, "The recorded registry target is not readable.");

        var hive = parts[0].Equals("HKLM", StringComparison.OrdinalIgnoreCase) ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using var key = baseKey.OpenSubKey(parts[1], writable: true);
            if (key == null) return new UndoOutcome(false, "The registry key no longer exists.");

            if (record.PreviousValue == null) key.DeleteValue(parts[2], throwOnMissingValue: false);
            else key.SetValue(parts[2], record.PreviousValue);

            return new UndoOutcome(true, "Registry value restored.");
        }
        catch (Exception ex)
        {
            return new UndoOutcome(false, ex.Message);
        }
    }

    /// <summary>Builds the "HKLM||subkey||value" target format used by registry undo records.</summary>
    public static string RegistryTarget(string hive, string subKey, string valueName) =>
        new StringBuilder().Append(hive).Append("||").Append(subKey).Append("||").Append(valueName).ToString();
}
