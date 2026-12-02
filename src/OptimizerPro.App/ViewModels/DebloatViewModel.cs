using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class DebloatViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private readonly List<InstalledAppViewModel> _all = new();

    private string _searchText = string.Empty;
    private bool _showKnownOnly = true;
    private string _riskFilter = "all";
    private bool _hasScanned;
    private bool _isConfirmVisible;
    private string _confirmText = string.Empty;
    private string _summaryText = "Not scanned yet";

    public DebloatViewModel(AppServices services)
    {
        _services = services;
        ScanCommand = new AsyncRelayCommand(ScanAsync) { OnError = Report };
        RemoveSelectedCommand = new AsyncRelayCommand(RequestRemoval) { OnError = Report };
        ConfirmRemoveCommand = new AsyncRelayCommand(ConfirmRemovalAsync) { OnError = Report };
        CancelConfirmCommand = new RelayCommand(() => IsConfirmVisible = false);
        SelectRecommendedCommand = new RelayCommand(SelectRecommended);
        SelectNoneCommand = new RelayCommand(() => SetSelection(false));
        ShowAllCommand = new RelayCommand(() => ShowKnownOnly = false);
        ShowDetectedCommand = new RelayCommand(() => ShowKnownOnly = true);
        FilterRiskCommand = new RelayCommand(parameter =>
        {
            if (parameter is string filter) SetRiskFilter(filter);
        });
        RemoveProvisionedCommand = new AsyncRelayCommand(RemoveProvisionedAsync) { OnError = Report };
    }

    public ObservableCollection<InstalledAppViewModel> Apps { get; } = new();

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RemoveSelectedCommand { get; }
    public AsyncRelayCommand ConfirmRemoveCommand { get; }
    public RelayCommand CancelConfirmCommand { get; }
    public RelayCommand SelectRecommendedCommand { get; }
    public RelayCommand SelectNoneCommand { get; }
    public RelayCommand ShowAllCommand { get; }
    public RelayCommand ShowDetectedCommand { get; }
    public RelayCommand FilterRiskCommand { get; }
    public AsyncRelayCommand RemoveProvisionedCommand { get; }

    public string RiskFilter => _riskFilter;
    public bool IsRiskAll => _riskFilter == "all";
    public bool IsRiskSafe => _riskFilter == "safe";
    public bool IsRiskCaution => _riskFilter == "caution";

    public string ProvisionedExplanation =>
        "Also removes the machine-wide copy so these applications do not come back for new users.";

    public bool IsWindows => OperatingSystem.IsWindows();
    public bool CanRemoveProvisioned => OperatingSystem.IsWindows() && Core.Infrastructure.Elevation.IsAdministrator;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value)) ApplyFilter();
        }
    }

    public bool ShowKnownOnly
    {
        get => _showKnownOnly;
        set
        {
            if (Set(ref _showKnownOnly, value))
            {
                ApplyFilter();
                RaiseAll(nameof(FilterHint));
            }
        }
    }

    public string FilterHint => ShowKnownOnly
        ? "Showing catalogued and manufacturer applications"
        : "Showing every installed Store application";

    public bool HasScanned { get => _hasScanned; private set => Set(ref _hasScanned, value); }
    public bool ShowEmptyState => HasScanned && Apps.Count == 0;
    public bool IsConfirmVisible { get => _isConfirmVisible; private set => Set(ref _isConfirmVisible, value); }
    public string ConfirmText { get => _confirmText; private set => Set(ref _confirmText, value); }
    public string SummaryText { get => _summaryText; private set => Set(ref _summaryText, value); }

    public string SelectedText
    {
        get
        {
            var selected = _all.Where(a => a.IsSelected && !a.App.IsRemoved).ToList();
            if (selected.Count == 0) return "Nothing selected";
            long bytes = selected.Sum(a => a.App.EstimatedSizeBytes);
            var count = selected.Count == 1 ? "1 app" : $"{selected.Count} apps";
            return bytes > 0 ? $"{count} · {ByteFormatter.Format(bytes)}" : count;
        }
    }

    public string SafetyNote =>
        "Windows components, drivers, security features, runtimes and the Store itself are blocked at the engine level and can never be removed, " +
        "whatever is selected. Removal is per user; the machine-wide copy is a separate administrator action.";

    public override async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (HasScanned || IsBusy) return;
        await ScanAsync().ConfigureAwait(true);
    }

    private async Task ScanAsync()
    {
        ClearStatus();
        IsBusy = true;
        IsConfirmVisible = false;

        try
        {
            var progress = new Progress<string>(message => SetStatus(message));
            var result = await _services.Debloat.ScanAsync(progress).ConfigureAwait(true);

            if (!result.Succeeded)
            {
                SummaryText = "Unavailable";
                SetStatus(result.Error ?? "The installed application list could not be read.", isError: true);
                HasScanned = true;
                return;
            }

            _all.Clear();
            foreach (var app in result.Apps)
            {
                var vm = new InstalledAppViewModel(app);
                RewireCommand(vm);
                _all.Add(vm);
            }

            HasScanned = true;
            ApplyFilter();
            Raise(nameof(ShowEmptyState));

            int known = _all.Count(a => a.IsKnown);
            SummaryText = $"{_all.Count} applications installed · {known} catalogued or manufacturer-installed";
            SetStatus($"Scan complete. {_all.Count} applications reviewed.");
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

    private void RewireCommand(InstalledAppViewModel vm)
    {
        // Each row owns its own command so the list template never needs a parent lookup.
        vm.RemoveCommand = new AsyncRelayCommand(() => RemoveSingleAsync(vm));
    }

    private void ApplyFilter()
    {
        IEnumerable<InstalledAppViewModel> query = _all;
        if (ShowKnownOnly) query = query.Where(a => a.IsKnown || a.IsBlocked);
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var text = SearchText.Trim();
            query = query.Where(a =>
                a.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                a.Category.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                a.PublisherText.Contains(text, StringComparison.OrdinalIgnoreCase));
        }

        query = _riskFilter switch
        {
            "safe" => query.Where(a => a.Risk == RiskLevel.Safe),
            "caution" => query.Where(a => a.Risk == RiskLevel.Caution),
            _ => query,
        };

        Apps.Clear();
        foreach (var app in query) Apps.Add(app);

        RaiseAll(nameof(SelectedText), nameof(ShowEmptyState));
    }

    private void SetRiskFilter(string filter)
    {
        _riskFilter = filter is "safe" or "caution" ? filter : "all";
        ApplyFilter();
        RaiseAll(nameof(RiskFilter), nameof(IsRiskAll), nameof(IsRiskSafe), nameof(IsRiskCaution));
    }

    private void SetSelection(bool selected)
    {
        foreach (var app in Apps) app.IsSelected = selected && app.CanRemove;
        Raise(nameof(SelectedText));
    }

    private void SelectRecommended()
    {
        foreach (var app in Apps)
        {
            app.IsSelected = app.CanRemove && app.App.IncludedByDefault;
        }

        Raise(nameof(SelectedText));
    }

    private Task RequestRemoval()
    {
        var selected = _all.Where(a => a.IsSelected && !a.App.IsRemoved && a.CanRemove).ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select at least one application first.");
            return Task.CompletedTask;
        }

        ConfirmText = "These applications will be removed for your account: " +
                      string.Join(", ", selected.Select(a => a.Name)) +
                      ". They can be reinstalled from the Microsoft Store.";
        IsConfirmVisible = true;
        return Task.CompletedTask;
    }

    private async Task ConfirmRemovalAsync()
    {
        var selected = _all.Where(a => a.IsSelected && !a.App.IsRemoved && a.CanRemove).ToList();
        IsConfirmVisible = false;
        if (selected.Count == 0) return;

        IsBusy = true;
        int removed = 0;
        long bytes = 0;
        var failures = new List<string>();

        try
        {
            foreach (var app in selected)
            {
                SetStatus($"Removing {app.Name}…");
                var outcome = await _services.Debloat.RemoveAsync(app.App, allUsers: false).ConfigureAwait(true);
                if (outcome.Success)
                {
                    removed++;
                    bytes += app.App.EstimatedSizeBytes;
                    app.MarkRemoved();
                    app.IsSelected = false;
                }
                else
                {
                    failures.Add(app.Name);
                }
            }

            Raise(nameof(SelectedText));
            ApplyFilter();

            var message = removed == 0
                ? "No applications were removed."
                : $"Removed {removed} application(s). Use History to review the change.";
            if (bytes > 0) message += $" About {ByteFormatter.Format(bytes)} freed.";
            if (failures.Count > 0) message += $" {failures.Count} failed: {string.Join(", ", failures.Take(3))}.";

            SetStatus(message, isError: failures.Count > 0);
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

    private async Task RemoveProvisionedAsync()
    {
        var selected = _all.Where(a => a.IsSelected).Select(a => a.PackageName).ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select at least one application first.");
            return;
        }

        IsBusy = true;
        try
        {
            SetStatus("Removing provisioned packages…");
            var outcome = await _services.Debloat.RemoveProvisionedAsync(selected).ConfigureAwait(true);
            SetStatus(outcome.Message, isError: !outcome.Success);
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

    private async Task RemoveSingleAsync(InstalledAppViewModel vm)
    {
        if (!vm.CanRemove || vm.App.IsRemoved) return;

        IsBusy = true;
        try
        {
            SetStatus($"Removing {vm.Name}…");
            var outcome = await _services.Debloat.RemoveAsync(vm.App, allUsers: false).ConfigureAwait(true);
            if (outcome.Success)
            {
                vm.MarkRemoved();
                vm.IsSelected = false;
                ApplyFilter();
                SetStatus($"{vm.Name} removed.");
            }
            else
            {
                SetStatus(outcome.Message, isError: true);
            }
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
}
