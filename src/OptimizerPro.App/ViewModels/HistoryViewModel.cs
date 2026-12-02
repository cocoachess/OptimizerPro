using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class HistoryViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private bool _hasRecords;
    private string _countText = "No changes recorded";

    public HistoryViewModel(AppServices services)
    {
        _services = services;
        RefreshCommand = new RelayCommand(Refresh);
        ClearCommand = new RelayCommand(Clear);
    }

    public ObservableCollection<HistoryItemViewModel> Items { get; } = new();
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ClearCommand { get; }

    public bool HasRecords { get => _hasRecords; private set => Set(ref _hasRecords, value); }
    public bool IsEmpty => !HasRecords;
    public string CountText { get => _countText; private set => Set(ref _countText, value); }

    public string Explanation =>
        "Every change this application makes is written to a local file in your user profile. Nothing is uploaded. " +
        "Reversible changes can be rolled back here; removals of applications or files cannot, and are labelled as such.";

    public string DataFolder => Core.Infrastructure.AppPaths.Root;

    public override Task LoadAsync(CancellationToken cancellationToken = default)
    {
        Refresh();
        return Task.CompletedTask;
    }

    private void Refresh()
    {
        Items.Clear();
        foreach (var record in _services.Journal.Records)
        {
            Items.Add(new HistoryItemViewModel(record, UndoAsync));
        }

        HasRecords = Items.Count > 0;
        Raise(nameof(IsEmpty));
        CountText = Items.Count switch
        {
            0 => "No changes recorded",
            1 => "1 recorded change",
            _ => $"{Items.Count} recorded changes",
        };
    }

    private async Task UndoAsync(HistoryItemViewModel vm)
    {
        ClearStatus();
        SetStatus("Undoing…");
        var outcome = await _services.Undo.UndoAsync(vm.Record).ConfigureAwait(true);
        vm.Refresh();
        SetStatus(outcome.Message, isError: !outcome.Success);
    }

    private async void Clear()
    {
        await _services.Journal.ClearAsync().ConfigureAwait(true);
        Refresh();
        SetStatus("History cleared. This only removes the local log; it does not undo anything.");
    }
}
