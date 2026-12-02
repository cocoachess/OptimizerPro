using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class JunkViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private string _selectedSizeText = "0 B";
    private string _foundSizeText = "—";
    private bool _hasScanned;
    private bool _isConfirmVisible;
    private string _confirmText = string.Empty;

    public JunkViewModel(AppServices services)
    {
        _services = services;

        foreach (var category in JunkRules.Build())
        {
            Categories.Add(new JunkCategoryViewModel(category, RecalculateSelection));
        }

        ScanCommand = new AsyncRelayCommand(ScanAsync) { OnError = Report };
        CleanCommand = new AsyncRelayCommand(() => CleanAsync(confirmed: false)) { OnError = Report };
        ConfirmCleanCommand = new AsyncRelayCommand(() => CleanAsync(confirmed: true)) { OnError = Report };
        CancelConfirmCommand = new RelayCommand(() => IsConfirmVisible = false);
        SelectSafeCommand = new RelayCommand(SelectSafe);
        SelectNoneCommand = new RelayCommand(() => SetSelection(false));
    }

    public ObservableCollection<JunkCategoryViewModel> Categories { get; } = new();

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand CleanCommand { get; }
    public AsyncRelayCommand ConfirmCleanCommand { get; }
    public RelayCommand CancelConfirmCommand { get; }
    public RelayCommand SelectSafeCommand { get; }
    public RelayCommand SelectNoneCommand { get; }

    public string SelectedSizeText { get => _selectedSizeText; private set => Set(ref _selectedSizeText, value); }
    public string FoundSizeText { get => _foundSizeText; private set => Set(ref _foundSizeText, value); }
    public bool HasScanned { get => _hasScanned; private set => Set(ref _hasScanned, value); }
    public bool IsConfirmVisible { get => _isConfirmVisible; private set => Set(ref _isConfirmVisible, value); }
    public string ConfirmText { get => _confirmText; private set => Set(ref _confirmText, value); }

    public string SafetyNote =>
        "Personal files, documents, pictures, downloads, passwords, cookies, bookmarks, browser sessions and application data are never touched. " +
        "Each rule is limited to regenerable caches and temporary data, and every deletion is validated again at the moment it happens.";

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
            var scanner = new JunkScanner();
            long total = 0;

            foreach (var item in Categories)
            {
                SetStatus($"Scanning {item.Name.ToLowerInvariant()}…");
                var result = await scanner.ScanAsync(item.Category).ConfigureAwait(true);
                item.Apply(result);
                total += result.SkippedEntirely ? 0 : result.Bytes;
            }

            FoundSizeText = ByteFormatter.Format(total);
            HasScanned = true;
            RecalculateSelection();
            SetStatus(total == 0 ? "Nothing to remove." : $"Found {ByteFormatter.Format(total)} in disposables.");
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

    private void RecalculateSelection()
    {
        long total = Categories.Where(c => c.IsSelected && c.Result is { SkippedEntirely: false }).Sum(c => c.Result!.Bytes);
        SelectedSizeText = ByteFormatter.Format(total);
    }

    private void SetSelection(bool selected)
    {
        foreach (var item in Categories)
        {
            item.IsSelected = selected && !item.IsSkipped;
        }

        RecalculateSelection();
    }

    private void SelectSafe() => SetSelection(true);

    private async Task CleanAsync(bool confirmed)
    {
        ClearStatus();
        var selected = Categories.Where(c => c.IsSelected && c.Result is { FileCount: > 0 }).ToList();
        if (selected.Count == 0)
        {
            SetStatus("Select at least one category first.");
            return;
        }

        var risky = selected.Where(c => c.Category.Risk == RiskLevel.Caution).ToList();
        if (risky.Count > 0 && !confirmed && _services.Settings.ConfirmDestructive)
        {
            ConfirmText = "This also affects: " + string.Join(", ", risky.Select(r => r.Name)) +
                          ". Emptying the Recycle Bin cannot be undone. Continue?";
            IsConfirmVisible = true;
            return;
        }

        IsConfirmVisible = false;
        IsBusy = true;

        try
        {
            var cleaner = new JunkCleaner();
            long bytes = 0;
            int files = 0;
            var problems = new List<string>();

            foreach (var item in selected)
            {
                SetStatus($"Cleaning {item.Name.ToLowerInvariant()}…");
                var result = await cleaner.CleanAsync(item.Category).ConfigureAwait(true);
                bytes += result.BytesFreed;
                files += result.FilesDeleted;
                if (result.Errors.Count > 0)
                {
                    problems.Add($"{item.Name}: {result.Errors[0]}");
                }

                item.Apply(new JunkScanResult
                {
                    Category = item.Category,
                    Bytes = Math.Max(0, (item.Result?.Bytes ?? 0) - result.BytesFreed),
                    FileCount = Math.Max(0, (item.Result?.FileCount ?? 0) - result.FilesDeleted),
                });
            }

            RecalculateSelection();
            HasScanned = true;

            var message = files == 0
                ? "Nothing could be removed — the files may be in use."
                : $"Removed {files:N0} files · {ByteFormatter.Format(bytes)} recovered.";

            if (problems.Count > 0) message += " " + problems[0];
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
}
