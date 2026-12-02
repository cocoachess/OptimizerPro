using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Manages the small, curated list of services a normal user can safely turn off.
/// Every change records the previous start type so it can be restored from the undo list.
/// </summary>
public sealed class ServiceOptimizer
{
    private sealed class ServiceDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("Name")] public string? Name { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("State")] public string? State { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("StartMode")] public string? StartMode { get; set; }
    }

    private readonly IProcessRunner _runner;
    private readonly ChangeJournal _journal;

    public ServiceOptimizer(IProcessRunner runner, ChangeJournal journal)
    {
        _runner = runner;
        _journal = journal;
    }

    public async Task<IReadOnlyList<ServiceInfo>> ScanAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<ServiceInfo>();

        var catalog = CatalogLoader.LoadServices().Services;
        var states = new Dictionary<string, ServiceDto>(StringComparer.OrdinalIgnoreCase);

        var script = "Get-CimInstance -ClassName Win32_Service | " +
                     "Select-Object Name,State,StartMode | ConvertTo-Json -Compress -Depth 2";
        var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);

        if (run.Success)
        {
            foreach (var dto in PsJson.ParseList<ServiceDto>(run.StdOut))
            {
                if (!string.IsNullOrWhiteSpace(dto.Name)) states[dto.Name] = dto;
            }
        }

        var list = new List<ServiceInfo>();
        foreach (var entry in catalog)
        {
            if (!states.TryGetValue(entry.Name, out var state))
            {
                continue; // Not installed on this machine.
            }

            var info = new ServiceInfo
            {
                Name = entry.Name,
                DisplayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Name : entry.DisplayName,
                Description = entry.Description,
                Category = entry.Category,
                Risk = entry.RiskLevel,
                CurrentStartType = NormaliseStartType(state.StartMode),
                CurrentState = string.IsNullOrWhiteSpace(state.State) ? "Unknown" : state.State!,
                Recommendation = entry.Recommendation,
                RecommendedStartType = entry.RecommendedStartType,
                IsSelected = entry.IncludedByDefault && entry.RiskLevel == RiskLevel.Safe,
            };

            if (ProtectedComponents.IsProtected(entry.Name, out var protectedReason))
            {
                info.CanChange = false;
                info.BlockedReason = protectedReason;
            }
            else if (state.StartMode?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true ||
                     state.StartMode?.Equals("System", StringComparison.OrdinalIgnoreCase) == true)
            {
                info.CanChange = false;
                info.BlockedReason = "This is a system driver. It cannot be changed by this application.";
            }

            list.Add(info);
        }

        list.Sort((a, b) =>
        {
            int risk = a.Risk.CompareTo(b.Risk);
            return risk != 0 ? risk : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });

        return list;
    }

    public static string NormaliseStartType(string? startMode) => startMode?.ToLowerInvariant() switch
    {
        "auto" => "Automatic",
        "manual" => "Manual",
        "disabled" => "Disabled",
        "boot" => "Boot",
        "system" => "System",
        _ => startMode ?? "Unknown",
    };

    public async Task<OperationOutcome> SetStartTypeAsync(ServiceInfo service, string startType, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Service management is only available on Windows.");
        if (!Elevation.IsAdministrator) return OperationOutcome.Fail("Changing a service needs administrator rights.");
        if (ProtectedComponents.IsProtected(service.Name, out var reason))
        {
            return OperationOutcome.Fail($"The service {service.Name} is protected.", reason);
        }

        var target = startType.ToLowerInvariant();
        if (target is not ("disabled" or "manual" or "auto"))
        {
            return OperationOutcome.Fail($"Unsupported start type '{startType}'.");
        }

        var previous = service.CurrentStartType;

        if (target == "disabled" && service.IsRunning)
        {
            // Stopping is best effort: a service with dependants may refuse, which is fine.
            await _runner.RunAsync("sc.exe", new[] { "stop", service.Name }, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        }

        var run = await _runner.RunAsync("sc.exe", new[] { "config", service.Name, "start=", target }, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        if (!run.Success)
        {
            return OperationOutcome.Fail($"Could not change {service.DisplayName}.", run.Combined);
        }

        await _journal.RecordAsync(new ChangeRecord
        {
            Kind = ChangeKind.ServiceStartupType,
            Target = service.Name,
            Description = $"{service.DisplayName} set to {startType}",
            PreviousValue = previous,
            AppliedValue = startType,
            Undoable = true,
        }, cancellationToken).ConfigureAwait(false);

        service.CurrentStartType = startType;
        if (target == "disabled") service.CurrentState = "Stopped";
        return OperationOutcome.Ok($"{service.DisplayName} set to {startType}.");
    }
}
