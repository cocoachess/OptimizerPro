using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Threading;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.ViewModels;

public sealed class NavigationItem : ViewModelBase
{
    private bool _isSelected;

    public required string Key { get; init; }
    public required string Label { get; init; }
    public required object ViewModel { get; init; }

    /// <summary>Keyboard shortcut shown at the right edge of the navigation row.</summary>
    public string Shortcut { get; init; } = string.Empty;

    /// <summary>A single ASCII mark so each page is recognisable at a glance.</summary>
    public string Glyph { get; init; } = "·";

    /// <summary>Navigates to this page. Set by the shell so item templates need no parent lookup.</summary>
    public System.Windows.Input.ICommand? Command { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private readonly DispatcherTimer _timer;
    private object _currentView = null!;
    private NavigationItem _currentItem = null!;
    private string _pageTitle = string.Empty;
    private string _pageSubtitle = string.Empty;
    private bool _monitoringEnabled = true;

    public MainViewModel(AppServices services)
    {
        Services = services;

        Dashboard = new DashboardViewModel(services, NavigateTo);
        Junk = new JunkViewModel(services);
        Debloat = new DebloatViewModel(services);
        Startup = new StartupViewModel(services);
        Performance = new PerformanceViewModel(services);
        Storage = new StorageViewModel(services);
        History = new HistoryViewModel(services);
        Settings = new SettingsViewModel(services, this);

        var navigate = new RelayCommand(parameter =>
        {
            if (parameter is NavigationItem item) Select(item);
        });

        NavItems = new ObservableCollection<NavigationItem>
        {
            new() { Command = navigate, Key = "dashboard", Label = "dashboard", Shortcut = "1", Glyph = "~", ViewModel = Dashboard },
            new() { Command = navigate, Key = "junk", Label = "junk files", Shortcut = "2", Glyph = "#", ViewModel = Junk },
            new() { Command = navigate, Key = "debloat", Label = "debloat", Shortcut = "3", Glyph = "*", ViewModel = Debloat },
            new() { Command = navigate, Key = "startup", Label = "startup", Shortcut = "4", Glyph = ">", ViewModel = Startup },
            new() { Command = navigate, Key = "performance", Label = "performance", Shortcut = "5", Glyph = "+", ViewModel = Performance },
            new() { Command = navigate, Key = "storage", Label = "storage", Shortcut = "6", Glyph = "=", ViewModel = Storage },
            new() { Command = navigate, Key = "history", Label = "history", Shortcut = "7", Glyph = "@", ViewModel = History },
            new() { Command = navigate, Key = "settings", Label = "settings", Shortcut = "8", Glyph = "%", ViewModel = Settings },
        };

        NavigateCommand = navigate;
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ElevateCommand = new RelayCommand(Elevate, () => OperatingSystem.IsWindows() && !Elevation.IsAdministrator);

        Select(NavItems[0]);

        // One timer for the whole application: 2 seconds, frozen while the window is minimised.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) =>
        {
            if (!MonitoringEnabled) return;
            Dashboard.UpdateSnapshot(Services.Monitor.Sample());
        };
    }

    public AppServices Services { get; }

    public DashboardViewModel Dashboard { get; }
    public JunkViewModel Junk { get; }
    public DebloatViewModel Debloat { get; }
    public StartupViewModel Startup { get; }
    public PerformanceViewModel Performance { get; }
    public StorageViewModel Storage { get; }
    public HistoryViewModel History { get; }
    public SettingsViewModel Settings { get; }

    public ObservableCollection<NavigationItem> NavItems { get; }
    public RelayCommand NavigateCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand ElevateCommand { get; }

    public bool MonitoringEnabled
    {
        get => _monitoringEnabled;
        set => Set(ref _monitoringEnabled, value);
    }

    public object CurrentView
    {
        get => _currentView;
        private set => Set(ref _currentView, value);
    }

    public string PageTitle
    {
        get => _pageTitle;
        private set => Set(ref _pageTitle, value);
    }

    public string Breadcrumb => "optimiserpro / " + PageTitle;

    public string PageSubtitle
    {
        get => _pageSubtitle;
        private set => Set(ref _pageSubtitle, value);
    }

    public bool IsElevated => Elevation.IsAdministrator;
    public string ElevationBadge => IsElevated ? "administrator" : "standard user";
    public string ElevationHint => IsElevated
        ? "some operations still ask for confirmation"
        : "some cleanup needs administrator rights";

    public string ThemeLabel
    {
        get
        {
            var variant = Application.Current?.RequestedThemeVariant;
            if (variant == ThemeVariant.Light) return "light";
            if (variant == ThemeVariant.Dark) return "dark";
            return "system";
        }
    }

    public string VersionText => "v" + AppInfo.Version;

    public void Start()
    {
        _timer.Start();
        Dashboard.UpdateSnapshot(Services.Monitor.Sample());
        _ = Dashboard.LoadAsync();
    }

    public void NavigateTo(string key)
    {
        var item = NavItems.FirstOrDefault(n => n.Key == key);
        if (item != null) Select(item);
    }

    private void Select(NavigationItem item)
    {
        if (_currentItem != null) _currentItem.IsSelected = false;
        _currentItem = item;
        item.IsSelected = true;

        CurrentView = item.ViewModel;
        PageTitle = item.Label;
        PageSubtitle = item.Key switch
        {
            "dashboard" => "overview, one-click optimisation and recent changes",
            "junk" => "remove disposable files, with what each one touches",
            "debloat" => "remove preinstalled apps - each labelled safe or caution",
            "startup" => "turn programs on or off at boot",
            "performance" => "optional services and scheduled tasks",
            "storage" => "disk usage, large files and maintenance",
            "history" => "every change, and how to undo it",
            "settings" => "one-click options, theme and privacy",
            _ => string.Empty,
        };
        Raise(nameof(Breadcrumb));

        if (item.ViewModel is PageViewModelBase page)
        {
            _ = page.LoadAsync();
        }
    }

    private void ToggleTheme()
    {
        var app = Application.Current;
        if (app == null) return;

        var next = app.RequestedThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        app.RequestedThemeVariant = next;
        Services.Settings.Theme = next == ThemeVariant.Dark ? "Dark" : "Light";
        Services.Settings.Save();

        RaiseAll(nameof(ThemeLabel));
        Settings.RefreshTheme();
    }

    private void Elevate()
    {
        if (Elevation.TryRelaunchElevated(out var error))
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown();
            }
        }
        else
        {
            Settings.ShowMessage("Could not restart as administrator: " + error, isError: true);
        }
    }

    public void RefreshElevation()
    {
        RaiseAll(nameof(IsElevated), nameof(ElevationBadge), nameof(ElevationHint));
        ElevateCommand.RaiseCanExecuteChanged();
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
