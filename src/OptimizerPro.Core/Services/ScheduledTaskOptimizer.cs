using System.Text.Json.Serialization;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Handles only the short list of clearly optional scheduled tasks in the catalogue.
/// Nothing under \Microsoft\Windows\ that Windows depends on is ever touched, and every
/// task can be re-enabled from the undo list.
/// </summary>
public sealed class ScheduledTaskOptimizer
{
    private sealed class TaskDto
    {
        [JsonPropertyName("TaskName")] public string? TaskName { get; set; }
        [JsonPropertyName("TaskPath")] public string? TaskPath { get; set; }
        [JsonPropertyName("State")] public string? State { get; set; }
    }

    private readonly IProcessRunner _runner;
    private readonly ChangeJournal _journal;

    public ScheduledTaskOptimizer(IProcessRunner runner, ChangeJournal journal)
    {
        _runner = runner;
        _journal = journal;
    }

    public async Task<IReadOnlyList<ScheduledTaskInfo>> ScanAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<ScheduledTaskInfo>();

        var catalog = CatalogLoader.LoadTasks().Tasks;
        var states = new Dictionary<string, TaskDto>(StringComparer.OrdinalIgnoreCase);

        // One PowerShell call for the whole catalogue; each lookup is cheap.
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("$ErrorActionPreference='SilentlyContinue'; $r=@();");
        foreach (var task in catalog)
        {
            builder.Append("$t=Get-ScheduledTask -TaskPath '").Append(task.Path).Append("' -TaskName '")
                .Append(task.Name).Append("'; if($t){$r+=[pscustomobject]@{TaskName=$t.TaskName;TaskPath=$t.TaskPath;State=[string]$t.State}};")
                .AppendLine();
        }

        builder.AppendLine("$r | ConvertTo-Json -Compress -Depth 2");

        var run = await _runner.PowerShellAsync(builder.ToString(), TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
        if (!run.Success) return Array.Empty<ScheduledTaskInfo>();

        foreach (var dto in PsJson.ParseList<TaskDto>(run.StdOut))
        {
            if (!string.IsNullOrWhiteSpace(dto.TaskName))
            {
                states[dto.TaskName] = dto;
            }
        }

        var list = new List<ScheduledTaskInfo>();
        foreach (var task in catalog)
        {
            if (!states.TryGetValue(task.Name, out var state)) continue;

            list.Add(new ScheduledTaskInfo
            {
                Path = task.Path,
                Name = task.Name,
                Description = task.Description,
                Category = task.Category,
                Risk = task.RiskLevel,
                Enabled = !string.Equals(state.State, "Disabled", StringComparison.OrdinalIgnoreCase),
                Recommendation = task.Recommendation,
                IsSelected = task.IncludedByDefault && task.RiskLevel == RiskLevel.Safe,
            });
        }

        return list;
    }

    public async Task<OperationOutcome> SetEnabledAsync(ScheduledTaskInfo task, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Task management is only available on Windows.");
        if (task.Risk == RiskLevel.Protected) return OperationOutcome.Fail("This task is protected.");

        var fullName = task.Path.EndsWith('\\') ? task.Path + task.Name : task.Path + "\\" + task.Name;
        var action = enabled ? "/enable" : "/disable";

        var run = await _runner.RunAsync("schtasks.exe", new[] { "/change", "/tn", fullName, action }, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        if (!run.Success)
        {
            var needsAdmin = !Elevation.IsAdministrator;
            return OperationOutcome.Fail(
                $"Could not {(enabled ? "enable" : "disable")} {task.Name}." + (needsAdmin ? " Try running as administrator." : string.Empty),
                run.Combined);
        }

        await _journal.RecordAsync(new ChangeRecord
        {
            Kind = ChangeKind.ScheduledTaskState,
            Target = fullName,
            Description = $"{(enabled ? "Enabled" : "Disabled")} scheduled task {task.Name}",
            PreviousValue = task.Enabled ? "Enabled" : "Disabled",
            AppliedValue = enabled ? "Enabled" : "Disabled",
            Undoable = true,
        }, cancellationToken).ConfigureAwait(false);

        task.Enabled = enabled;
        return OperationOutcome.Ok($"{task.Name} {(enabled ? "enabled" : "disabled")}.");
    }
}
