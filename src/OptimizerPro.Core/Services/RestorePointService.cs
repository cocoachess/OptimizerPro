using System.Globalization;
using Microsoft.Win32;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Creates a System Restore checkpoint before a session of changes.
///
/// Two things stop Windows from making one on a stock Windows 11 install, and both are handled
/// here: System Protection is usually off for the system drive (no amount of cajoling creates a
/// checkpoint until it is on), and Windows normally allows one checkpoint per 24 hours (the
/// frequency value is lowered only for the duration of the call and restored immediately).
/// </summary>
public sealed class RestorePointService
{
    private const string SystemRestoreKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    private const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore";
    private const string FrequencyValue = "SystemRestorePointCreationFrequency";
    private const string DisableValue = "DisableSR";

    private readonly IProcessRunner _runner;
    private readonly ChangeJournal _journal;

    public RestorePointService(IProcessRunner runner, ChangeJournal journal)
    {
        _runner = runner;
        _journal = journal;
    }

    public async Task<OperationOutcome> CreateAsync(string description = "OptimizerPro", CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("System Restore is only available on Windows.");
        if (!Elevation.IsAdministrator) return OperationOutcome.Fail("Creating a restore point needs administrator rights.");

        // Turned off by policy: nothing this app does can work around it, so say so plainly.
        var turnedOff = ReadTurnedOffReason();
        if (turnedOff != null) return OperationOutcome.Fail(turnedOff);

        // Protection is off by default on many Windows 11 installs; a checkpoint is impossible
        // until the system drive is protected. Keep going even if this fails, because a machine
        // that already has protection only fails here for cosmetic reasons.
        var protectionNote = await EnsureProtectionAsync(cancellationToken).ConfigureAwait(false);

        var cadence = RelaxCadence();
        ProcessResult run;
        try
        {
            var script =
                "$ErrorActionPreference='Stop'; " +
                $"Checkpoint-Computer -Description '{Escape(Description(description))}' " +
                "-RestorePointType 'MODIFY_SETTINGS'";

            run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(5), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            RestoreCadence(cadence);
        }

        if (run.Success) return await RecordAsync(cancellationToken).ConfigureAwait(false);

        // The cmdlet takes an extra hop through the WMI provider; ask the System Restore API
        // directly before giving up on the checkpoint.
        var direct = SystemRestoreApi.TryCreate(Description(description), out var status, out var apiError);
        if (direct) return await RecordAsync(cancellationToken).ConfigureAwait(false);

        var detail = Join(protectionNote, run.Combined, apiError, SystemRestoreApi.DescribeStatus(status));
        return OperationOutcome.Fail(Explain(run.Combined, apiError, status), detail);
    }

    private static string Description(string description) =>
        $"{description} - {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}";

    private static string Escape(string text) => text.Replace("'", "''", StringComparison.Ordinal);

    private async Task<OperationOutcome> RecordAsync(CancellationToken cancellationToken)
    {
        await _journal.RecordAsync(new ChangeRecord
        {
            Kind = ChangeKind.RestorePoint,
            Target = "SystemRestore",
            Description = "Created a System Restore checkpoint",
            Undoable = false,
            Note = "Open System Restore from Windows search to roll back to this checkpoint.",
        }, cancellationToken).ConfigureAwait(false);

        return OperationOutcome.Ok("System Restore checkpoint created. Open System Restore from Windows search to roll back to it.");
    }

    /// <summary>
    /// Enables System Protection for the system drive. Idempotent, so it is safe to run on every
    /// attempt. Returns a note to show only when the command failed.
    /// </summary>
    private async Task<string?> EnsureProtectionAsync(CancellationToken cancellationToken)
    {
        var script = "$ErrorActionPreference='Stop'; Enable-ComputerRestore -Drive \"$env:SystemDrive\\\"";
        ProcessResult run;
        try
        {
            run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return $"System Protection could not be enabled: {ex.Message}";
        }

        if (run.Success) return null;

        var reason = FirstLine(run.Combined);
        return "System Protection is off for the system drive and could not be turned on" +
               (reason.Length > 0 ? $": {reason}" : ".");
    }

    /// <summary>A message when System Restore is disabled by policy, otherwise null.</summary>
    private static string? ReadTurnedOffReason()
    {
        try
        {
            using var policy = Registry.LocalMachine.OpenSubKey(PolicyKey);
            if (policy?.GetValue(DisableValue) is int policyDisabled && policyDisabled != 0)
            {
                return "System Restore is turned off by Group Policy on this PC, so no checkpoint can be created. " +
                       "Ask your administrator to allow System Restore (Computer Configuration → Administrative Templates → System → System Restore).";
            }
        }
        catch
        {
            // An unreadable policy key just means we cannot see a policy.
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(SystemRestoreKey);
            var value = key?.GetValue(DisableValue);
            if (value is int disabled && disabled != 0)
            {
                return "System Restore is turned off on this PC, so no checkpoint can be created. " +
                       "Turn it on in System Properties → System Protection, then try again.";
            }
        }
        catch
        {
            // Non-critical.
        }

        return null;
    }

    private sealed record CadenceState(bool HadKey, object? Value, RegistryValueKind Kind);

    /// <summary>Allows more than one checkpoint in 24 hours, for the length of this call only.</summary>
    private static CadenceState? RelaxCadence()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(SystemRestoreKey, writable: true);
            if (key == null) return null;

            var had = key.GetValueNames().Contains(FrequencyValue, StringComparer.OrdinalIgnoreCase);
            var value = had ? key.GetValue(FrequencyValue) : null;
            var kind = had ? key.GetValueKind(FrequencyValue) : RegistryValueKind.DWord;

            key.SetValue(FrequencyValue, 0, RegistryValueKind.DWord);
            return new CadenceState(had, value, kind);
        }
        catch
        {
            // Without the tweak Windows may still allow the checkpoint; try anyway.
            return null;
        }
    }

    private static void RestoreCadence(CadenceState? state)
    {
        if (state == null) return;

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(SystemRestoreKey, writable: true);
            if (key == null) return;

            if (!state.HadKey)
            {
                key.DeleteValue(FrequencyValue, throwOnMissingValue: false);
                return;
            }

            var kind = state.Value is int ? RegistryValueKind.DWord : state.Kind;
            key.SetValue(FrequencyValue, state.Value ?? 0, kind);
        }
        catch
        {
            // Non-critical.
        }
    }

    /// <summary>Turns whatever Windows said into a sentence that names the cause and the next step.</summary>
    private static string Explain(string cmdletOutput, string? apiError, int status)
    {
        var text = string.Join(' ', new[] { cmdletOutput, apiError }.Where(s => !string.IsNullOrWhiteSpace(s)));

        if (LooksLike(text, "0x80070422", "1058", "service cannot be started", "service is disabled"))
        {
            return "Windows could not start the services System Restore depends on. " +
                   "Set the “Volume Shadow Copy” (vss) service to Manual in Services, then try again.";
        }

        if (LooksLike(text, "0x8004231f", "insufficient", "not enough", "low disk space"))
        {
            return "Windows does not have enough reserved space to hold a restore point. " +
                   "Free some disk space, or raise the maximum usage under System Properties → System Protection → Configure.";
        }

        if (LooksLike(text, "0x80070005", "access is denied"))
        {
            return "Windows denied access to System Restore. Restart OptimizerPro as administrator and try again.";
        }

        if (LooksLike(text, "24 hour", "24-hour", "frequency", "already been created"))
        {
            return "Windows already has a checkpoint from the last 24 hours and refused a second one. " +
                   "The existing checkpoint is still there; run the changes and roll back to it if needed.";
        }

        if (LooksLike(text, "0x80042316", "0x8004230f", "0x800423f4", "shadow copy"))
        {
            return "Windows could not take the snapshot a restore point needs (a Volume Shadow Copy error). " +
                   "Restart the PC and try again; if it keeps failing, check the VSS writers in Event Viewer.";
        }

        var code = status != 0 ? $" (0x{status:X8})" : string.Empty;
        return "Windows could not create a restore point" + code + ". " +
               "Continuing is still possible: every registry, service, task and startup change is journaled and can be undone from History.";
    }

    private static bool LooksLike(string text, params string[] needles) =>
        needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));

    private static string FirstLine(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0) return trimmed;
        }

        return string.Empty;
    }

    private static string Join(params string?[] parts) =>
        string.Join(Environment.NewLine, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
}
