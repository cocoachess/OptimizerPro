using System.Diagnostics;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>One line in the review sheet shown before anything is changed.</summary>
public sealed class OptimizationPlanItem
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required string Title { get; init; }
    public string Detail { get; init; } = string.Empty;
    public long EstimatedBytes { get; init; }
    public int EstimatedCount { get; init; }
    public string? Warning { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Safe;
    public bool Included { get; set; } = true;
    public object? Payload { get; init; }

    public string SizeText => EstimatedBytes > 0 ? ByteFormatter.Format(EstimatedBytes) : string.Empty;

    public string RiskNote => Risk switch
    {
        RiskLevel.Safe => "reversible or regenerated",
        RiskLevel.Caution => "review before applying",
        _ => "never applied",
    };
}

public sealed class OptimizationPlan
{
    public List<OptimizationPlanItem> Items { get; } = new();
    public OneClickOptions Options { get; init; } = new();
    public DateTime CreatedUtc { get; } = DateTime.UtcNow;

    public long EstimatedBytes => Items.Where(i => i.Included).Sum(i => i.EstimatedBytes);
    public int IncludedCount => Items.Count(i => i.Included);
    public bool IsEmpty => Items.Count == 0;
}

public sealed record ItemResult(string Title, bool Success, string Message, long BytesFreed);

public sealed class OptimizationReport
{
    public List<ItemResult> Results { get; } = new();
    public TimeSpan Duration { get; set; }
    public bool Cancelled { get; set; }
    public long BytesFreed => Results.Sum(r => r.BytesFreed);
    public int Succeeded => Results.Count(r => r.Success);
    public int Failed => Results.Count(r => !r.Success);
}

/// <summary>
/// Builds the one-click plan (measure only), then executes exactly what the plan said.
/// The plan is always shown to the user before execution, including the reclaimable size.
/// </summary>
public sealed class OptimizationRunner
{
    private readonly AppSettings _settings;
    private readonly JunkScanner _scanner;
    private readonly JunkCleaner _cleaner;
    private readonly DebloatService _debloat;
    private readonly StartupService _startup;
    private readonly ServiceOptimizer _services;
    private readonly ScheduledTaskOptimizer _tasks;
    private readonly StorageAnalyzer _storage;
    private readonly RestorePointService _restorePoints;

    public OptimizationRunner(
        AppSettings settings,
        JunkScanner scanner,
        JunkCleaner cleaner,
        DebloatService debloat,
        StartupService startup,
        ServiceOptimizer services,
        ScheduledTaskOptimizer tasks,
        StorageAnalyzer storage,
        RestorePointService restorePoints)
    {
        _settings = settings;
        _scanner = scanner;
        _cleaner = cleaner;
        _debloat = debloat;
        _startup = startup;
        _services = services;
        _tasks = tasks;
        _storage = storage;
        _restorePoints = restorePoints;
    }

    public async Task<OptimizationPlan> BuildPlanAsync(
        OneClickOptions options,
        IProgress<ProgressUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var plan = new OptimizationPlan { Options = options };

        if (_settings.CreateRestorePoint && OperatingSystem.IsWindows())
        {
            plan.Items.Add(new OptimizationPlanItem
            {
                Id = "restore-point",
                Kind = "restore",
                Title = "Create a System Restore checkpoint",
                Detail = Elevation.IsAdministrator
                    ? "A rollback point is created before anything changes."
                    : "Needs administrator rights; it is skipped when the app is not elevated.",
                Included = Elevation.IsAdministrator,
                Warning = Elevation.IsAdministrator ? null : "Run as administrator to include a checkpoint.",
            });
        }

        if (options.CleanJunk)
        {
            progress?.Report(new ProgressUpdate("Measuring disposable files…"));
            foreach (var category in JunkRules.Build())
            {
                if (!category.IncludedByDefault || category.Risk != RiskLevel.Safe) continue;
                if (_settings.ExcludedJunkCategories.Contains(category.Id)) continue;

                var measured = await _scanner.ScanAsync(category, cancellationToken).ConfigureAwait(false);
                if (measured.SkippedEntirely) continue;
                if (measured.Bytes == 0) continue;

                plan.Items.Add(new OptimizationPlanItem
                {
                    Id = "junk-" + category.Id,
                    Kind = "junk",
                    Title = category.Name,
                    Detail = category.WhatItTouches,
                    EstimatedBytes = measured.Bytes,
                    EstimatedCount = measured.FileCount,
                    Payload = category,
                });
            }
        }

        if (options.DisableOptionalServices && OperatingSystem.IsWindows())
        {
            progress?.Report(new ProgressUpdate("Checking optional services…"));
            var catalog = CatalogLoader.LoadServices().Services
                .Where(s => s.IncludedByDefault && s.RiskLevel == RiskLevel.Safe)
                .ToList();

            if (catalog.Count > 0)
            {
                var services = await _services.ScanAsync(cancellationToken).ConfigureAwait(false);
                var targets = services
                    .Where(s => s.CanChange && s.Risk == RiskLevel.Safe &&
                                catalog.Any(c => c.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase)) &&
                                !s.CurrentStartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (targets.Count > 0)
                {
                    plan.Items.Add(new OptimizationPlanItem
                    {
                        Id = "services",
                        Kind = "services",
                        Title = "Disable telemetry and unused services",
                        Detail = string.Join(", ", targets.Select(t => t.DisplayName)),
                        EstimatedCount = targets.Count,
                        Payload = targets,
                        Included = Elevation.IsAdministrator,
                        Warning = Elevation.IsAdministrator ? null : "Needs administrator rights.",
                    });
                }
            }
        }

        if (options.DisableOptionalTasks && OperatingSystem.IsWindows())
        {
            progress?.Report(new ProgressUpdate("Checking scheduled tasks…"));
            var tasks = await _tasks.ScanAsync(cancellationToken).ConfigureAwait(false);
            var targets = tasks.Where(t => t.CanChange && t.IsSelected && t.Enabled && t.Risk == RiskLevel.Safe).ToList();

            if (targets.Count > 0)
            {
                plan.Items.Add(new OptimizationPlanItem
                {
                    Id = "tasks",
                    Kind = "tasks",
                    Title = "Disable optional scheduled tasks",
                    Detail = string.Join(", ", targets.Select(t => t.Name)),
                    EstimatedCount = targets.Count,
                    Payload = targets,
                    Included = Elevation.IsAdministrator,
                    Warning = Elevation.IsAdministrator ? null : "Needs administrator rights.",
                });
            }
        }

        if (options.TrimStartup && OperatingSystem.IsWindows())
        {
            progress?.Report(new ProgressUpdate("Checking startup programs…"));
            var entries = await _startup.ScanAsync(cancellationToken).ConfigureAwait(false);
            var targets = entries.Where(e => e.Enabled && e.IsKnown && e.Risk == RiskLevel.Safe).ToList();

            if (targets.Count > 0)
            {
                plan.Items.Add(new OptimizationPlanItem
                {
                    Id = "startup",
                    Kind = "startup",
                    Title = "Turn off optional startup programs",
                    Detail = string.Join(", ", targets.Select(t => t.Name)),
                    EstimatedCount = targets.Count,
                    Payload = targets,
                    Included = Elevation.IsAdministrator,
                    Warning = Elevation.IsAdministrator ? null : "Needs administrator rights.",
                });
            }
        }

        if (options.RemoveBloatware && OperatingSystem.IsWindows())
        {
            progress?.Report(new ProgressUpdate("Checking preinstalled applications…"));
            var scan = await _debloat.ScanAsync(null, cancellationToken).ConfigureAwait(false);
            var targets = scan.Apps
                .Where(a => a.IsRemovalAllowed && a.IncludedByDefault && a.Risk == RiskLevel.Safe)
                .ToList();

            if (targets.Count > 0)
            {
                plan.Items.Add(new OptimizationPlanItem
                {
                    Id = "apps",
                    Kind = "apps",
                    Title = "Remove preinstalled applications",
                    Detail = string.Join(", ", targets.Select(t => t.DisplayName)),
                    EstimatedCount = targets.Count,
                    EstimatedBytes = targets.Sum(t => t.EstimatedSizeBytes),
                    Payload = targets,
                    Risk = RiskLevel.Caution,
                    Warning = "Removed apps can be reinstalled from the Microsoft Store.",
                });
            }
        }

        if (options.StorageMaintenance && OperatingSystem.IsWindows())
        {
            plan.Items.Add(new OptimizationPlanItem
            {
                Id = "storage",
                Kind = "storage",
                Title = "Run Windows storage optimisation",
                Detail = "Uses Optimize-Volume: Retrim on SSDs, defragmentation on hard disks. May take several minutes.",
                Risk = RiskLevel.Caution,
                Included = Elevation.IsAdministrator,
                Warning = Elevation.IsAdministrator ? null : "Needs administrator rights.",
            });
        }

        progress?.Report(new ProgressUpdate("Plan ready."));
        return plan;
    }

    public async Task<OptimizationReport> ExecuteAsync(
        OptimizationPlan plan,
        IProgress<ProgressUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var report = new OptimizationReport();
        var stopwatch = Stopwatch.StartNew();
        var included = plan.Items.Where(i => i.Included).ToList();
        int index = 0;

        foreach (var item in included)
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            double fraction = included.Count == 0 ? 0 : (double)(index - 1) / included.Count;
            progress?.Report(new ProgressUpdate(item.Title + "…", fraction));

            try
            {
                var result = item.Kind switch
                {
                    "restore" => await RunRestorePointAsync(cancellationToken).ConfigureAwait(false),
                    "junk" => await RunJunkAsync(item, cancellationToken).ConfigureAwait(false),
                    "services" => await RunServicesAsync(item, cancellationToken).ConfigureAwait(false),
                    "tasks" => await RunTasksAsync(item, cancellationToken).ConfigureAwait(false),
                    "startup" => await RunStartupAsync(item, cancellationToken).ConfigureAwait(false),
                    "apps" => await RunAppsAsync(item, progress, cancellationToken).ConfigureAwait(false),
                    "storage" => await RunStorageAsync(cancellationToken).ConfigureAwait(false),
                    _ => new ItemResult(item.Title, false, "Unknown operation.", 0),
                };
                report.Results.Add(result);
            }
            catch (OperationCanceledException)
            {
                report.Cancelled = true;
                throw;
            }
            catch (Exception ex)
            {
                report.Results.Add(new ItemResult(item.Title, false, ex.Message, 0));
            }
        }

        progress?.Report(new ProgressUpdate("Finished.", 1));
        stopwatch.Stop();
        report.Duration = stopwatch.Elapsed;
        return report;
    }

    private async Task<ItemResult> RunRestorePointAsync(CancellationToken cancellationToken)
    {
        var outcome = await _restorePoints.CreateAsync("OptimizerPro", cancellationToken).ConfigureAwait(false);
        return new ItemResult("Restore point", outcome.Success, outcome.Message, 0);
    }

    private async Task<ItemResult> RunJunkAsync(OptimizationPlanItem item, CancellationToken cancellationToken)
    {
        if (item.Payload is not JunkCategory category)
        {
            return new ItemResult(item.Title, false, "Category unavailable.", 0);
        }

        var result = await _cleaner.CleanAsync(category, cancellationToken).ConfigureAwait(false);
        var message = result.Summary;
        if (result.Errors.Count > 0) message += $" · {result.Errors.Count} file(s) could not be removed";
        // Files held open by a running program are expected and are reported, not treated as a failure.
        var success = result.FilesDeleted > 0 || result.Errors.Count == 0;
        return new ItemResult(item.Title, success, message, result.BytesFreed);
    }

    private async Task<ItemResult> RunServicesAsync(OptimizationPlanItem item, CancellationToken cancellationToken)
    {
        if (item.Payload is not List<ServiceInfo> services)
        {
            return new ItemResult(item.Title, false, "Service list unavailable.", 0);
        }

        if (!Elevation.IsAdministrator)
        {
            return new ItemResult(item.Title, false, "Skipped: needs administrator rights.", 0);
        }

        int changed = 0;
        var failures = new List<string>();
        foreach (var service in services)
        {
            var outcome = await _services.SetStartTypeAsync(service, service.RecommendedStartType, cancellationToken).ConfigureAwait(false);
            if (outcome.Success) changed++;
            else failures.Add(service.Name);
        }

        return new ItemResult(item.Title,
            failures.Count == 0,
            changed == 0 ? "Nothing to change." : $"{changed} service(s) updated" + (failures.Count > 0 ? $", {failures.Count} failed" : string.Empty),
            0);
    }

    private async Task<ItemResult> RunTasksAsync(OptimizationPlanItem item, CancellationToken cancellationToken)
    {
        if (item.Payload is not List<ScheduledTaskInfo> tasks)
        {
            return new ItemResult(item.Title, false, "Task list unavailable.", 0);
        }

        if (!Elevation.IsAdministrator)
        {
            return new ItemResult(item.Title, false, "Skipped: needs administrator rights.", 0);
        }

        int changed = 0;
        foreach (var task in tasks)
        {
            var outcome = await _tasks.SetEnabledAsync(task, false, cancellationToken).ConfigureAwait(false);
            if (outcome.Success) changed++;
        }

        return new ItemResult(item.Title, true, changed == 0 ? "Nothing to change." : $"{changed} task(s) disabled", 0);
    }

    private async Task<ItemResult> RunStartupAsync(OptimizationPlanItem item, CancellationToken cancellationToken)
    {
        if (item.Payload is not List<StartupEntry> entries)
        {
            return new ItemResult(item.Title, false, "Startup list unavailable.", 0);
        }

        int changed = 0;
        foreach (var entry in entries)
        {
            var outcome = await _startup.SetEnabledAsync(entry, false, cancellationToken).ConfigureAwait(false);
            if (outcome.Success) changed++;
        }

        return new ItemResult(item.Title, true, changed == 0 ? "Nothing to change." : $"{changed} startup program(s) disabled", 0);
    }

    private async Task<ItemResult> RunAppsAsync(OptimizationPlanItem item, IProgress<ProgressUpdate>? progress, CancellationToken cancellationToken)
    {
        if (item.Payload is not List<InstalledApp> apps)
        {
            return new ItemResult(item.Title, false, "Application list unavailable.", 0);
        }

        int removed = 0;
        long bytes = 0;
        var failures = new List<string>();

        foreach (var app in apps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ProgressUpdate($"Removing {app.DisplayName}…"));
            var outcome = await _debloat.RemoveAsync(app, allUsers: false, null, cancellationToken).ConfigureAwait(false);
            if (outcome.Success)
            {
                removed++;
                bytes += app.EstimatedSizeBytes;
            }
            else
            {
                failures.Add(app.DisplayName);
            }
        }

        var message = removed == 0 ? "Nothing removed." : $"{removed} application(s) removed";
        if (failures.Count > 0) message += $" · {failures.Count} failed";
        return new ItemResult(item.Title, failures.Count == 0, message, bytes);
    }

    private async Task<ItemResult> RunStorageAsync(CancellationToken cancellationToken)
    {
        var root = StorageAnalyzer.DefaultScanRoot();
        var letter = root.TrimEnd('\\', '/', ':');
        var outcome = await _storage.OptimizeVolumeAsync(letter, cancellationToken).ConfigureAwait(false);
        return new ItemResult("Storage optimisation", outcome.Success, outcome.Message, 0);
    }
}
