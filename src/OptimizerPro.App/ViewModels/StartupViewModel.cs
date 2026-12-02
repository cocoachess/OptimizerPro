using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class StartupViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private readonly List<StartupEntryViewModel> _all = new();
    private bool _hasScanned;
    private string _enabledText = "—";
    private string _totalText = "—";
    private string _searchText = string.Empty;

    public StartupViewModel(AppServices services)
    {
        _services = services;
        ScanCommand = new AsyncRelayCommand(ScanAsync) { OnError = Report };
    }

    public ObservableCollection<StartupEntryViewModel> Entries { get; } = new();
    public AsyncRelayCommand ScanCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value)) ApplyFilter();
        }
    }

    public bool HasScanned { get => _hasScanned; private set => Set(ref _hasScanned, value); }
    public bool ShowEmptyState => HasScanned && Entries.Count == 0;
    public string EnabledText { get => _enabledText; private set => Set(ref _enabledText, value); }
    public string TotalText { get => _totalText; private set => Set(ref _totalText, value); }

    public string Explanation =>
        "Disabling an entry is exactly what Task Manager does: the program is never deleted, only marked as not starting automatically, " +
        "and you can switch it back on at any time. Antivirus and driver components are marked and should stay enabled.";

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
            var entries = await _services.Startup.ScanAsync().ConfigureAwait(true);
            _all.Clear();
            foreach (var entry in entries)
            {
                _all.Add(new StartupEntryViewModel(entry, ToggleAsync));
            }

            HasScanned = true;
            ApplyFilter();
            UpdateCounts();
            Raise(nameof(ShowEmptyState));
            SetStatus(entries.Count == 0
                ? "No startup programs were found."
                : $"{entries.Count} startup entries found.");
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

    private void ApplyFilter()
    {
        IEnumerable<StartupEntryViewModel> query = _all;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var text = SearchText.Trim();
            query = query.Where(e =>
                e.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                e.PublisherText.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                e.Command.Contains(text, StringComparison.OrdinalIgnoreCase));
        }

        Entries.Clear();
        foreach (var entry in query) Entries.Add(entry);
        Raise(nameof(ShowEmptyState));
    }

    private void UpdateCounts()
    {
        int enabled = _all.Count(e => e.IsEnabled);
        EnabledText = enabled == 1 ? "1 enabled" : $"{enabled} enabled";
        TotalText = _all.Count == 1 ? "1 entry" : $"{_all.Count} entries";
    }

    private async Task ToggleAsync(StartupEntryViewModel vm)
    {
        ClearStatus();
        var target = !vm.Entry.Enabled;
        var outcome = await _services.Startup.SetEnabledAsync(vm.Entry, target).ConfigureAwait(true);
        vm.Refresh();
        UpdateCounts();
        SetStatus(outcome.Message, isError: !outcome.Success);
    }
}
