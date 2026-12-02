using OptimizerPro.App.Mvvm;

namespace OptimizerPro.App.ViewModels;

/// <summary>Common state every page needs: a busy flag and one honest status line.</summary>
public abstract class PageViewModelBase : ViewModelBase
{
    private bool _isBusy;
    private string _statusText = string.Empty;
    private bool _statusIsError;

    public bool IsBusy
    {
        get => _isBusy;
        protected set
        {
            if (Set(ref _isBusy, value)) Raise(nameof(IsIdle));
        }
    }

    public bool IsIdle => !_isBusy;

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (Set(ref _statusText, value)) Raise(nameof(HasStatus));
        }
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => Set(ref _statusIsError, value);
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);

    protected void SetStatus(string message, bool isError = false)
    {
        StatusIsError = isError;
        StatusText = message;
    }

    protected void ClearStatus()
    {
        StatusIsError = false;
        StatusText = string.Empty;
    }

    protected void Report(Exception ex) => SetStatus(ex.Message, isError: true);

    /// <summary>Called when the page becomes visible; scans happen here, never at startup.</summary>
    public virtual Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
