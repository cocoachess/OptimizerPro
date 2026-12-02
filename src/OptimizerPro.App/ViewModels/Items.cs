using System.Windows.Input;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Models;

namespace OptimizerPro.App.ViewModels;

public sealed class JunkCategoryViewModel : ViewModelBase
{
    private readonly JunkCategory _category;
    private JunkScanResult? _result;
    private bool _isSelected;

    public JunkCategoryViewModel(JunkCategory category, Action selectionChanged)
    {
        _category = category;
        SelectionChanged = selectionChanged;
        _isSelected = category.IncludedByDefault;
    }

    private Action SelectionChanged { get; }

    public JunkCategory Category => _category;
    public string Name => _category.Name;
    public string Description => _category.Description;
    public string WhatItTouches => "Touches: " + _category.WhatItTouches;
    public string Warning => _category.Warning ?? string.Empty;
    public bool HasWarning => !string.IsNullOrWhiteSpace(_category.Warning);
    public bool RequiresAdmin => _category.RequiresAdmin;
    public string AdminText => _category.RequiresAdmin ? "Needs administrator" : "No administrator needed";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (Set(ref _isSelected, value)) SelectionChanged();
        }
    }

    public void Apply(JunkScanResult result)
    {
        _result = result;
        RaiseAll(nameof(SizeText), nameof(FileCountText), nameof(DetailText), nameof(IsSkipped), nameof(SkippedReason), nameof(HasContent));
    }

    public JunkScanResult? Result => _result;

    public RiskLevel Risk => _category.Risk;

    public string RiskNote => _category.Risk == RiskLevel.Safe
        ? "regenerated automatically"
        : "permanent once removed";

    public string SizeText => _result == null ? "—" : _result.SizeText;

    public bool HasContent => _result is { FileCount: > 0 } && !_result.SkippedEntirely;

    public bool IsSkipped => _result?.SkippedEntirely ?? false;

    public string SkippedReason => _result?.SkipReason ?? string.Empty;

    public string FileCountText
    {
        get
        {
            if (_result == null) return "Not scanned yet";
            if (_result.SkippedEntirely) return _result.SkipReason ?? "Skipped";
            return _result.FileCount == 1 ? "1 file" : $"{_result.FileCount:N0} files";
        }
    }

    public string DetailText
    {
        get
        {
            if (_result == null) return "Not scanned yet";
            if (_result.SkippedEntirely) return _result.SkipReason ?? "Skipped";
            if (_result.Warnings.Count > 0) return $"{_result.Warnings[0]}";
            return $"Can recover {_result.SizeText}";
        }
    }
}

public sealed class InstalledAppViewModel : ViewModelBase
{
    private readonly InstalledApp _app;

    public InstalledAppViewModel(InstalledApp app)
    {
        _app = app;
        _isSelected = app.IncludedByDefault;
    }

    private bool _isSelected;

    public InstalledApp App => _app;
    public string PackageName => _app.PackageName;
    public string Name => _app.DisplayName;
    public string Category => _app.Category;
    public string Description => _app.Description;
    public string PublisherText => string.IsNullOrWhiteSpace(_app.Publisher) ? "Unknown publisher" : _app.Publisher;
    public string SizeText => _app.SizeText;
    public string AfterRemovalText => _app.AfterRemoval == null ? string.Empty : "Still works: " + _app.AfterRemoval;
    public bool HasAfterRemoval => !string.IsNullOrWhiteSpace(_app.AfterRemoval);
    public bool CanRemove => _app.IsRemovalAllowed;
    public bool IsBlocked => !_app.IsRemovalAllowed;
    public string BlockedReason => _app.BlockedReason ?? string.Empty;
    public bool IsRemoved { get => _app.IsRemoved; }

    public string RiskText => _app.Risk switch
    {
        RiskLevel.Safe => "Safe to remove",
        RiskLevel.Caution => "Check first",
        _ => "Protected",
    };

    public RiskLevel Risk => IsBlocked ? RiskLevel.Protected : _app.Risk;

    public string RiskNote => IsBlocked
        ? "cannot be removed"
        : _app.Risk == RiskLevel.Safe
            ? "safe to remove"
            : "check what it does";

    public bool IsCaution => _app.Risk == RiskLevel.Caution;
    public bool IsProtected => _app.Risk == RiskLevel.Protected || _app.IsNonRemovable;
    public bool IsKnown => _app.IsKnown;

    public ICommand? RemoveCommand { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!CanRemove) return;
            if (Set(ref _isSelected, value)) _app.IsSelected = value;
        }
    }

    public void MarkRemoved()
    {
        _app.IsRemoved = true;
        Raise(nameof(IsRemoved));
    }
}

public sealed class StartupEntryViewModel : ViewModelBase
{
    private readonly StartupEntry _entry;

    public StartupEntryViewModel(StartupEntry entry, Func<StartupEntryViewModel, Task> toggle)
    {
        _entry = entry;
        ToggleCommand = new AsyncRelayCommand(() => toggle(this));
    }

    public StartupEntry Entry => _entry;
    public string Name => _entry.Name;
    public string Command => _entry.Command;
    public string PublisherText => string.IsNullOrWhiteSpace(_entry.Publisher) ? "Unknown publisher" : _entry.Publisher;
    public string ScopeText => _entry.ScopeText;
    public string SourceText => _entry.SourceText;
    public string AdviceText => _entry.Advice ?? string.Empty;
    public bool HasAdvice => !string.IsNullOrWhiteSpace(_entry.Advice);
    public RiskLevel Risk => _entry.Risk;

    public string RiskNote => _entry.Risk == RiskLevel.Safe
        ? "safe to turn off"
        : "keep it on if unsure";

    public string StateText => _entry.Enabled ? "Enabled" : "Disabled";
    public bool IsEnabled => _entry.Enabled;
    public AsyncRelayCommand ToggleCommand { get; }
    public string ToggleText => _entry.Enabled ? "[ disable ]" : "[ enable ]";

    public void Refresh()
    {
        RaiseAll(nameof(IsEnabled), nameof(StateText), nameof(ToggleText));
    }
}

public sealed class ServiceItemViewModel : ViewModelBase
{
    private readonly ServiceInfo _service;
    private bool _isSelected;

    public ServiceItemViewModel(ServiceInfo service)
    {
        _service = service;
        _isSelected = service.IsSelected;
    }

    public ServiceInfo Service => _service;
    public string Name => _service.DisplayName;
    public string Description => _service.Description;
    public string Category => _service.Category;
    public string StateText => _service.CurrentState.Equals("Running", StringComparison.OrdinalIgnoreCase)
        ? "Running"
        : _service.CurrentState;
    public bool IsRunning => _service.IsRunning;
    public string StartTypeText => _service.CurrentStartType;
    public string RecommendationText => _service.Recommendation ?? string.Empty;
    public bool HasRecommendation => !string.IsNullOrWhiteSpace(_service.Recommendation);
    public bool CanChange => _service.CanChange;
    public string BlockedReason => _service.BlockedReason ?? string.Empty;
    public string RiskText => _service.Risk switch
    {
        RiskLevel.Safe => "Safe",
        RiskLevel.Caution => "Trade-off",
        _ => "Protected",
    };

    public RiskLevel Risk => _service.Risk;

    public string RiskNote => _service.Risk == RiskLevel.Safe
        ? "safe to disable"
        : "check what uses it";

    public bool IsCaution => _service.Risk == RiskLevel.Caution;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!CanChange) return;
            if (Set(ref _isSelected, value)) _service.IsSelected = value;
        }
    }

    public void Refresh() => RaiseAll(nameof(StateText), nameof(StartTypeText), nameof(IsRunning));
}

public sealed class TaskItemViewModel : ViewModelBase
{
    private readonly ScheduledTaskInfo _task;
    private bool _isSelected;

    public TaskItemViewModel(ScheduledTaskInfo task, Func<TaskItemViewModel, Task> toggle)
    {
        _task = task;
        _isSelected = task.IsSelected;
        ToggleCommand = new AsyncRelayCommand(() => toggle(this));
    }

    public ScheduledTaskInfo Task => _task;
    public string Name => _task.Name;
    public string Path => _task.Path;
    public string Description => _task.Description;
    public string Category => _task.Category;
    public bool IsEnabled => _task.Enabled;
    public string StateText => _task.Enabled ? "Enabled" : "Disabled";
    public string ToggleText => _task.Enabled ? "[ disable ]" : "[ enable ]";
    public string RecommendationText => _task.Recommendation ?? string.Empty;
    public bool HasRecommendation => !string.IsNullOrWhiteSpace(_task.Recommendation);

    public RiskLevel Risk => _task.Risk;

    public string RiskNote => _task.Risk == RiskLevel.Safe
        ? "safe to turn off"
        : "check what uses it";

    public AsyncRelayCommand ToggleCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (Set(ref _isSelected, value)) _task.IsSelected = value;
        }
    }

    public void Refresh() => RaiseAll(nameof(IsEnabled), nameof(StateText), nameof(ToggleText));
}

public sealed class StorageNodeViewModel : ViewModelBase
{
    public StorageNodeViewModel(StorageNode node, double shareOfLargest, int depth)
    {
        Node = node;
        Share = shareOfLargest;
        Indent = new Avalonia.Thickness(depth * 16, 0, 0, 0);
    }

    public StorageNode Node { get; }
    public string Name => Node.Name;
    public string SizeText => Node.SizeText;
    public string DetailText => Node.AccessDenied
        ? "Some folders could not be read"
        : $"{Node.FileCount:N0} files";
    public double Share { get; }
    public Avalonia.Thickness Indent { get; }
}

public sealed class HistoryItemViewModel : ViewModelBase
{
    private readonly ChangeRecord _record;

    public HistoryItemViewModel(ChangeRecord record, Func<HistoryItemViewModel, Task> undo)
    {
        _record = record;
        UndoCommand = new AsyncRelayCommand(() => undo(this));
    }

    public ChangeRecord Record => _record;
    public string Title => _record.Description;
    public string KindText => _record.KindText;
    public string TimeText => _record.TimeText;
    public bool CanUndo => _record.Undoable && !_record.Undone;
    public bool IsUndone => _record.Undone;
    public string StateText => _record.Undone ? "Undone" : _record.Undoable ? "Reversible" : "Not reversible";
    public string NoteText => _record.Note ?? string.Empty;
    public bool HasNote => !string.IsNullOrWhiteSpace(_record.Note);
    public AsyncRelayCommand UndoCommand { get; }

    public void Refresh() => RaiseAll(nameof(CanUndo), nameof(IsUndone), nameof(StateText));
}
