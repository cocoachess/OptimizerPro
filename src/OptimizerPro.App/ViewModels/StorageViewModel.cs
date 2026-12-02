using System.Collections.ObjectModel;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class StorageViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private DriveOverview? _selectedDrive;
    private string _totalText = "—";
    private string _filesText = "—";
    private string _mediaText = "—";
    private string _progressText = string.Empty;
    private bool _hasAnalyzed;
    private bool _isConfirmVisible;
    private string _confirmText = string.Empty;

    public StorageViewModel(AppServices services)
    {
        _services = services;
        RefreshCommand = new RelayCommand(RefreshDrives);
        AnalyzeCommand = new AsyncRelayCommand(AnalyzeAsync) { OnError = Report };
        OptimizeCommand = new AsyncRelayCommand(OptimizeVolumeAsync) { OnError = Report };
        ConfirmOptimizeCommand = new AsyncRelayCommand(OptimizeVolumeConfirmedAsync) { OnError = Report };
        CancelConfirmCommand = new RelayCommand(() => IsConfirmVisible = false);
    }

    public ObservableCollection<DriveItemViewModel> Drives { get; } = new();
    public ObservableCollection<StorageNodeViewModel> Folders { get; } = new();
    public ObservableCollection<LargeFile> LargeFiles { get; } = new();

    public RelayCommand RefreshCommand { get; }
    public AsyncRelayCommand AnalyzeCommand { get; }
    public AsyncRelayCommand OptimizeCommand { get; }
    public AsyncRelayCommand ConfirmOptimizeCommand { get; }
    public RelayCommand CancelConfirmCommand { get; }

    public string TotalText { get => _totalText; private set => Set(ref _totalText, value); }
    public string FilesText { get => _filesText; private set => Set(ref _filesText, value); }
    public string MediaText { get => _mediaText; private set => Set(ref _mediaText, value); }
    public string ProgressText { get => _progressText; private set => Set(ref _progressText, value); }
    public bool HasAnalyzed { get => _hasAnalyzed; private set => Set(ref _hasAnalyzed, value); }
    public bool IsConfirmVisible { get => _isConfirmVisible; private set => Set(ref _isConfirmVisible, value); }
    public string ConfirmText { get => _confirmText; private set => Set(ref _confirmText, value); }
    public bool HasLargeFiles => LargeFiles.Count > 0;

    public DriveOverview? SelectedDrive
    {
        get => _selectedDrive;
        set
        {
            if (!Set(ref _selectedDrive, value)) return;
            RaiseAll(nameof(DriveDetailText));
            _ = AnalyzeAsync();
        }
    }

    public string DriveDetailText => SelectedDrive == null
        ? "No fixed drive found"
        : $"{SelectedDrive.UsageText} · {SelectedDrive.FreeText} of {SelectedDrive.TotalText}";

    public string Explanation =>
        "Analysis reads real file sizes and never follows symbolic links. Maintenance uses Windows Optimize-Volume, which trims solid-state drives " +
        "and defragments hard disks using the same engine as the built-in Optimise Drives tool.";

    public override Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (Drives.Count == 0) RefreshDrives();
        return Task.CompletedTask;
    }

    private void RefreshDrives()
    {
        var current = SelectedDrive?.Name;
        Drives.Clear();
        foreach (var drive in StorageAnalyzer.GetDrives())
        {
            Drives.Add(new DriveItemViewModel(drive, SelectDrive));
        }

        SelectDrive(Drives.FirstOrDefault(d => d.Drive.Name == current)?.Drive ?? Drives.FirstOrDefault()?.Drive);
    }

    private void SelectDrive(DriveOverview? drive)
    {
        _selectedDrive = drive;
        RaiseAll(nameof(SelectedDrive), nameof(DriveDetailText));

        foreach (var item in Drives)
        {
            item.IsSelected = drive != null && item.Drive.Name == drive.Name;
        }

        if (drive != null) _ = AnalyzeAsync();
    }

    private async Task AnalyzeAsync()
    {
        if (SelectedDrive == null || IsBusy) return;

        ClearStatus();
        IsBusy = true;
        HasAnalyzed = false;
        ProgressText = "Reading folders…";
        Folders.Clear();
        LargeFiles.Clear();

        try
        {
            var root = SelectedDrive.Name + Path.DirectorySeparatorChar;
            var progress = new Progress<ProgressUpdate>(update => ProgressText = update.Message);
            var result = await _services.Storage.AnalyzeAsync(root, 100L * 1024 * 1024, progress).ConfigureAwait(true);

            var largest = result.TopLevel.Count == 0 ? 1 : Math.Max(1, result.TopLevel[0].Bytes);
            foreach (var node in result.TopLevel)
            {
                Folders.Add(new StorageNodeViewModel(node, Math.Clamp((double)node.Bytes / largest, 0.01, 1), 0));
                foreach (var child in node.Children.OrderByDescending(c => c.Bytes).Take(4))
                {
                    Folders.Add(new StorageNodeViewModel(child, Math.Clamp((double)child.Bytes / largest, 0.01, 1), 1));
                }
            }

            foreach (var file in result.LargeFiles.Take(40))
            {
                LargeFiles.Add(new LargeFile
                {
                    Path = file.Path,
                    Bytes = file.Bytes,
                    LastWrite = file.LastWrite,
                    IsJunkCandidate = file.IsJunkCandidate,
                });
            }

            TotalText = ByteFormatter.Format(result.TotalExamined);
            FilesText = $"{result.FilesExamined:N0} files";
            HasAnalyzed = true;
            Raise(nameof(HasLargeFiles));

            MediaText = "Checking disk type…";
            var media = await _services.Storage.GetMediaInfoAsync(SelectedDrive.Name).ConfigureAwait(true);
            MediaText = media == null ? "Disk type unknown" : $"{media.MediaType} — {media.RecommendedAction}";

            SetStatus(result.Warnings.Count > 0
                ? $"Analysed {ByteFormatter.Format(result.TotalExamined)}. {result.Warnings[0]}"
                : $"Analysed {ByteFormatter.Format(result.TotalExamined)} across {result.FilesExamined:N0} files.");
        }
        catch (Exception ex)
        {
            Report(ex);
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }

    private async Task OptimizeVolumeAsync()
    {
        if (SelectedDrive == null) return;

        if (!Elevation.IsAdministrator)
        {
            SetStatus("Windows storage optimisation needs administrator rights. Restart OptimizerPro as administrator.", isError: true);
            return;
        }

        var media = await _services.Storage.GetMediaInfoAsync(SelectedDrive.Name).ConfigureAwait(true);
        var action = media?.RecommendedAction ?? "the appropriate Windows optimisation";
        ConfirmText = $"Windows will run Optimize-Volume on {SelectedDrive.Name} and apply {action}. " +
                      "This can take several minutes and should not be interrupted.";
        IsConfirmVisible = true;
    }

    private async Task OptimizeVolumeConfirmedAsync()
    {
        IsConfirmVisible = false;
        if (SelectedDrive == null) return;

        IsBusy = true;
        ProgressText = "Running Windows Optimize-Volume…";
        try
        {
            var outcome = await _services.Storage.OptimizeVolumeAsync(SelectedDrive.Name).ConfigureAwait(true);
            SetStatus(outcome.Message, isError: !outcome.Success);
        }
        catch (Exception ex)
        {
            Report(ex);
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }
}

/// <summary>One selectable drive in the storage page's drive strip.</summary>
public sealed class DriveItemViewModel : ViewModelBase
{
    private bool _isSelected;

    public DriveItemViewModel(DriveOverview drive, Action<DriveOverview> select)
    {
        Drive = drive;
        SelectCommand = new RelayCommand(() => select(Drive));
    }

    public DriveOverview Drive { get; }
    public RelayCommand SelectCommand { get; }
    public string Label => $"[ {Drive.Name} ]";
    public string Detail => Drive.FreeText;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}
