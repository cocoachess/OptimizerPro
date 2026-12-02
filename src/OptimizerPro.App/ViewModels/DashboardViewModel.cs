using System.Collections.ObjectModel;
using Avalonia.Threading;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.App.ViewModels;

public sealed class DashboardViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private readonly Action<string> _navigate;

    private SystemSnapshot _snapshot = new();
    private string _reclaimableText = "—";
    private string _reclaimableCaption = "Measuring disposable files…";
    private string _factStartup = "—";
    private string _factServices = "—";
    private string _factApps = "—";
    private string _progressText = string.Empty;
    private double _progressValue;
    private bool _isProgressVisible;
    private bool _isReviewVisible;
    private bool _isBusyWorking;
    private OptimizationPlan? _plan;
    private string _reviewSummary = string.Empty;
    private string _lastRunSummary = string.Empty;
    private bool _hasLastRun;

    public DashboardViewModel(AppServices services, Action<string> navigate)
    {
        _services = services;
        _navigate = navigate;
        Device = SystemMonitor.DescribeMachine();

        PrepareCommand = new AsyncRelayCommand(PrepareAsync) { OnError = Report };
        ApplyCommand = new AsyncRelayCommand(ApplyAsync) { OnError = Report };
        CancelCommand = new RelayCommand(() => IsReviewVisible = false);
        RefreshCommand = new AsyncRelayCommand(() => LoadAsync()) { OnError = Report };
        OpenStartupCommand = new RelayCommand(() => _navigate("startup"));
        OpenDebloatCommand = new RelayCommand(() => _navigate("debloat"));
        OpenPerformanceCommand = new RelayCommand(() => _navigate("performance"));
        OpenHistoryCommand = new RelayCommand(() => _navigate("history"));
    }

    public DeviceInfo Device { get; }
    public string DeviceLine => $"{Device.OperatingSystem}";
    public string DeviceDetailLine =>
        $"{Device.MachineName} · {Device.LogicalProcessors} logical processors · up to {FormatUptime(Device.Uptime)}";

    public string PrivacyLine => "Runs entirely on this PC. No account, no telemetry, no network activity.";

    public SystemSnapshot Snapshot
    {
        get => _snapshot;
        private set => Set(ref _snapshot, value);
    }

    public ObservableCollection<OptimizationPlanItem> PlanItems { get; } = new();
    public ObservableCollection<HistoryItemViewModel> RecentChanges { get; } = new();

    public string ReclaimableText
    {
        get => _reclaimableText;
        private set => Set(ref _reclaimableText, value);
    }

    public string ReclaimableCaption
    {
        get => _reclaimableCaption;
        private set => Set(ref _reclaimableCaption, value);
    }

    public string FactStartup { get => _factStartup; private set => Set(ref _factStartup, value); }
    public string FactServices { get => _factServices; private set => Set(ref _factServices, value); }
    public string FactApps { get => _factApps; private set => Set(ref _factApps, value); }

    public string ProgressText { get => _progressText; private set => Set(ref _progressText, value); }

    public double ProgressValue
    {
        get => _progressValue;
        private set
        {
            if (Set(ref _progressValue, value)) Raise(nameof(ProgressFraction));
        }
    }

    public double ProgressFraction => Math.Clamp(_progressValue / 100d, 0d, 1d);
    public bool IsProgressVisible { get => _isProgressVisible; private set => Set(ref _isProgressVisible, value); }

    public bool IsReviewVisible
    {
        get => _isReviewVisible;
        private set
        {
            if (Set(ref _isReviewVisible, value)) Raise(nameof(IsReviewHidden));
        }
    }

    public bool IsReviewHidden => !IsReviewVisible;

    public bool IsBusyWorking
    {
        get => _isBusyWorking;
        private set
        {
            if (Set(ref _isBusyWorking, value)) Raise(nameof(CanInteract));
        }
    }

    public bool CanInteract => !IsBusyWorking;

    public string ReviewSummary { get => _reviewSummary; private set => Set(ref _reviewSummary, value); }
    public string LastRunSummary { get => _lastRunSummary; private set => Set(ref _lastRunSummary, value); }
    public bool HasLastRun { get => _hasLastRun; private set => Set(ref _hasLastRun, value); }

    public AsyncRelayCommand PrepareCommand { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenStartupCommand { get; }
    public RelayCommand OpenDebloatCommand { get; }
    public RelayCommand OpenPerformanceCommand { get; }
    public RelayCommand OpenHistoryCommand { get; }

    public void UpdateSnapshot(SystemSnapshot snapshot) => Snapshot = snapshot;

    public override async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            UpdateSnapshot(_services.Monitor.Sample());
            await Task.WhenAll(RefreshJunkAsync(cancellationToken), RefreshFactsAsync(cancellationToken)).ConfigureAwait(true);
            RefreshRecentChanges();
        }
        catch (Exception ex)
        {
            Report(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshJunkAsync(CancellationToken cancellationToken)
    {
        try
        {
            var scanner = new JunkScanner();
            long total = 0;
            int categories = 0;

            foreach (var category in JunkRules.Build())
            {
                if (category.Risk != RiskLevel.Safe || category.SpecialHandler != null) continue;
                var result = await scanner.ScanAsync(category, cancellationToken).ConfigureAwait(true);
                if (result.SkippedEntirely) continue;

                // Only count what this user can actually remove right now.
                if (category.RequiresAdmin && !Core.Infrastructure.Elevation.IsAdministrator) continue;

                total += result.Bytes;
                if (result.Bytes > 0) categories++;
            }

            ReclaimableText = ByteFormatter.Format(total);
            ReclaimableCaption = total == 0
                ? "Nothing worth removing was found."
                : $"{categories} safe categories · measured, not estimated";
        }
        catch (Exception ex)
        {
            ReclaimableCaption = "Could not measure: " + ex.Message;
        }
    }

    private async Task RefreshFactsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var entries = await _services.Startup.ScanAsync(cancellationToken).ConfigureAwait(true);
            int enabled = entries.Count(e => e.Enabled);
            FactStartup = enabled == 1 ? "1 program" : $"{enabled} programs";
        }
        catch
        {
            FactStartup = "Unavailable";
        }

        try
        {
            var services = await _services.Services.ScanAsync(cancellationToken).ConfigureAwait(true);
            int optional = services.Count(s => s.IsRunning && s.CanChange);
            FactServices = optional == 1 ? "1 running" : $"{optional} running";
        }
        catch
        {
            FactServices = "Unavailable";
        }

        try
        {
            var apps = await _services.Debloat.ScanAsync(null, cancellationToken).ConfigureAwait(true);
            if (!apps.Succeeded)
            {
                FactApps = "Unavailable";
            }
            else
            {
                int known = apps.Apps.Count(a => a.IsKnown && a.IncludedByDefault);
                FactApps = known == 1 ? "1 detected" : $"{known} detected";
            }
        }
        catch
        {
            FactApps = "Unavailable";
        }
    }

    private void RefreshRecentChanges()
    {
        RecentChanges.Clear();
        foreach (var record in _services.Journal.Records.Take(4))
        {
            RecentChanges.Add(new HistoryItemViewModel(record, _ => Task.CompletedTask));
        }
    }

    private async Task PrepareAsync()
    {
        ClearStatus();
        IsBusyWorking = true;
        IsReviewVisible = false;
        IsProgressVisible = true;
        ProgressValue = 0;

        try
        {
            var progress = new Progress<ProgressUpdate>(update =>
            {
                ProgressText = update.Message;
                if (update.IsDeterminate) ProgressValue = update.Fraction * 100;
            });

            _plan = await _services.Optimizer.BuildPlanAsync(_services.Settings.OneClick, progress).ConfigureAwait(true);

            PlanItems.Clear();
            foreach (var item in _plan.Items) PlanItems.Add(item);

            if (_plan.IsEmpty)
            {
                SetStatus("Nothing to do — your system is already clean.");
                return;
            }

            ReviewSummary = $"{_plan.IncludedCount} changes · {ByteFormatter.Format(_plan.EstimatedBytes)} will be recovered";
            IsReviewVisible = true;
            SetStatus("Review the list below. Nothing has been changed yet.");
        }
        catch (Exception ex)
        {
            Report(ex);
        }
        finally
        {
            IsBusyWorking = false;
            IsProgressVisible = false;
            ProgressText = string.Empty;
        }
    }

    private async Task ApplyAsync()
    {
        if (_plan == null) return;

        IsBusyWorking = true;
        IsProgressVisible = true;
        ProgressValue = 0;
        ClearStatus();

        try
        {
            var progress = new Progress<ProgressUpdate>(update =>
            {
                ProgressText = update.Message;
                if (update.IsDeterminate) ProgressValue = update.Fraction * 100;
            });

            var report = await _services.Optimizer.ExecuteAsync(_plan, progress).ConfigureAwait(true);
            IsReviewVisible = false;
            _plan = null;

            var parts = new List<string>
            {
                $"{report.Succeeded} of {report.Results.Count} steps completed",
                $"{ByteFormatter.Format(report.BytesFreed)} recovered",
            };
            if (report.Failed > 0) parts.Add($"{report.Failed} failed");

            LastRunSummary = string.Join(" · ", parts);
            HasLastRun = true;

            var failures = report.Results.Where(r => !r.Success).ToList();
            if (failures.Count > 0)
            {
                SetStatus("Finished with issues: " + string.Join("; ", failures.Take(2).Select(f => $"{f.Title} — {f.Message}")), isError: true);
            }
            else
            {
                SetStatus($"Done in {report.Duration.TotalSeconds:0.0}s · {ByteFormatter.Format(report.BytesFreed)} recovered.");
            }

            await LoadAsync().ConfigureAwait(true);
            RefreshRecentChanges();
        }
        catch (Exception ex)
        {
            Report(ex);
        }
        finally
        {
            IsBusyWorking = false;
            IsProgressVisible = false;
            ProgressText = string.Empty;
        }
    }

    private static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1) return $"{uptime.Days}d {uptime.Hours}h uptime";
        if (uptime.TotalHours >= 1) return $"{uptime.Hours}h {uptime.Minutes}m uptime";
        return $"{uptime.Minutes}m uptime";
    }
}
