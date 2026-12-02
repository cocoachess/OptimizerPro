using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class PerformanceViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private bool _hasScanned;
    private string _servicesSummary = "—";
    private string _tasksSummary = "—";
    private bool _isConfirmVisible;
    private string _confirmText = string.Empty;
    private string _restorePointNote = string.Empty;

    public PerformanceViewModel(AppServices services)
    {
        _services = services;
        ScanCommand = new AsyncRelayCommand(ScanAsync) { OnError = Report };
        ApplyServicesCommand = new AsyncRelayCommand(ApplyServicesAsync) { OnError = Report };
        ApplyTasksCommand = new AsyncRelayCommand(ApplyTasksAsync) { OnError = Report };
        RestorePointCommand = new AsyncRelayCommand(CreateRestorePointAsync) { OnError = Report };
        ConfirmApplyServicesCommand = new AsyncRelayCommand(ApplyServicesConfirmedAsync) { OnError = Report };
        CancelConfirmCommand = new RelayCommand(() => IsConfirmVisible = false);
    }

    public ObservableCollection<ServiceItemViewModel> Services { get; } = new();
    public ObservableCollection<TaskItemViewModel> Tasks { get; } = new();

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand ApplyServicesCommand { get; }
    public AsyncRelayCommand ApplyTasksCommand { get; }
    public AsyncRelayCommand RestorePointCommand { get; }
    public AsyncRelayCommand ConfirmApplyServicesCommand { get; }
    public RelayCommand CancelConfirmCommand { get; }

    public bool IsElevated => Elevation.IsAdministrator;
    public string ElevationNote => IsElevated
        ? "Running with administrator rights."
        : "Changing services needs administrator rights. Restart OptimizerPro as administrator.";

    public bool HasScanned { get => _hasScanned; private set => Set(ref _hasScanned, value); }
    public bool ServicesEmpty => HasScanned && Services.Count == 0;
    public bool TasksEmpty => HasScanned && Tasks.Count == 0;
    public string ServicesSummary { get => _servicesSummary; private set => Set(ref _servicesSummary, value); }
    public string TasksSummary { get => _tasksSummary; private set => Set(ref _tasksSummary, value); }
    public bool IsConfirmVisible { get => _isConfirmVisible; private set => Set(ref _isConfirmVisible, value); }
    public string ConfirmText { get => _confirmText; private set => Set(ref _confirmText, value); }

    /// <summary>What Windows said when a restore point could not be made, for the detail line.</summary>
    public string RestorePointNote
    {
        get => _restorePointNote;
        private set
        {
            if (Set(ref _restorePointNote, value)) Raise(nameof(HasRestorePointNote));
        }
    }

    public bool HasRestorePointNote => !string.IsNullOrWhiteSpace(RestorePointNote);

    public string Explanation =>
        "Only a short, hand-reviewed list of optional services and scheduled tasks is shown. Windows Update, Defender, the firewall, networking, " +
        "audio and the service host are protected in code and never appear here. Every change records the previous setting so it can be undone.";

    public override async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (HasScanned || IsBusy) return;
        await ScanAsync().ConfigureAwait(true);
    }

    private async Task ScanAsync()
    {
        ClearStatus();
        IsBusy = true;
        try
        {
            var services = await _services.Services.ScanAsync().ConfigureAwait(true);
            Services.Clear();
            foreach (var service in services) Services.Add(new ServiceItemViewModel(service));

            var tasks = await _services.Tasks.ScanAsync().ConfigureAwait(true);
            Tasks.Clear();
            foreach (var task in tasks) Tasks.Add(new TaskItemViewModel(task, ToggleTaskAsync));

            HasScanned = true;
            RaiseAll(nameof(ServicesEmpty), nameof(TasksEmpty));
            var running = services.Count(s => s.IsRunning);
            ServicesSummary = $"{services.Count} optional services · {running} running";
            TasksSummary = $"{tasks.Count} optional tasks · {tasks.Count(t => t.Enabled)} enabled";
            SetStatus($"{services.Count} services and {tasks.Count} scheduled tasks found.");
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

    private Task ApplyServicesAsync()
    {
        var selected = Services.Where(s => s.IsSelected && s.CanChange).ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select at least one service first.");
            return Task.CompletedTask;
        }

        if (!Elevation.IsAdministrator)
        {
            SetStatus("Changing services needs administrator rights. Restart the app as administrator from Settings.", isError: true);
            return Task.CompletedTask;
        }

        ConfirmText = "These services will be set to their recommended start type: " +
                      string.Join(", ", selected.Select(s => s.Name)) +
                      ". Each change is recorded and can be undone from History.";
        IsConfirmVisible = true;
        return Task.CompletedTask;
    }

    private async Task ApplyServicesConfirmedAsync()
    {
        IsConfirmVisible = false;
        var selected = Services.Where(s => s.IsSelected && s.CanChange).ToList();
        IsBusy = true;
        int changed = 0;
        var problems = new List<string>();

        try
        {
            foreach (var item in selected)
            {
                SetStatus($"Updating {item.Name}…");
                var outcome = await _services.Services.SetStartTypeAsync(item.Service, item.Service.RecommendedStartType).ConfigureAwait(true);
                item.Refresh();
                if (outcome.Success) changed++;
                else problems.Add(item.Name);
            }

            var message = changed == 0
                ? "No services were changed."
                : $"{changed} service(s) updated. Undo from History if needed.";
            if (problems.Count > 0) message += $" {problems.Count} failed.";
            SetStatus(message, isError: problems.Count > 0);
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

    private async Task ApplyTasksAsync()
    {
        var selected = Tasks.Where(t => t.IsSelected && t.IsEnabled).ToList();
        if (selected.Count == 0)
        {
            SetStatus("No enabled tasks are selected.");
            return;
        }

        IsBusy = true;
        int changed = 0;
        try
        {
            foreach (var task in selected)
            {
                var outcome = await _services.Tasks.SetEnabledAsync(task.Task, false).ConfigureAwait(true);
                task.Refresh();
                if (outcome.Success) changed++;
            }

            TasksSummary = $"{Tasks.Count} optional tasks · {Tasks.Count(t => t.IsEnabled)} enabled";
            SetStatus(changed == 0 ? "No tasks were changed." : $"{changed} task(s) disabled.");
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

    private async Task ToggleTaskAsync(TaskItemViewModel vm)
    {
        var target = !vm.Task.Enabled;
        var outcome = await _services.Tasks.SetEnabledAsync(vm.Task, target).ConfigureAwait(true);
        vm.Refresh();
        TasksSummary = $"{Tasks.Count} optional tasks · {Tasks.Count(t => t.IsEnabled)} enabled";
        SetStatus(outcome.Message, isError: !outcome.Success);
    }

    private async Task CreateRestorePointAsync()
    {
        ClearStatus();
        RestorePointNote = string.Empty;
        IsBusy = true;
        try
        {
            SetStatus("Asking Windows to create a restore point…");
            var outcome = await _services.RestorePoints.CreateAsync().ConfigureAwait(true);
            SetStatus(outcome.Message, isError: !outcome.Success);
            if (!outcome.Success) RestorePointNote = outcome.Error ?? string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
