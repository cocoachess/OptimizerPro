using System.Diagnostics;
using OptimizerPro.App.Mvvm;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Services;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.App.ViewModels;

public sealed class SettingsViewModel : PageViewModelBase
{
    private readonly AppServices _services;
    private readonly MainViewModel _main;

    public SettingsViewModel(AppServices services, MainViewModel main)
    {
        _services = services;
        _main = main;

        SetThemeCommand = new RelayCommand(parameter =>
        {
            if (parameter is string theme) SetTheme(theme);
        });

        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        ElevateCommand = new RelayCommand(() => _main.ElevateCommand.Execute(null));
        CreateShortcutCommand = new AsyncRelayCommand(CreateShortcutAsync) { OnError = Report };
    }

    private AppSettings Settings => _services.Settings;

    public RelayCommand SetThemeCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand ElevateCommand { get; }
    public AsyncRelayCommand CreateShortcutCommand { get; }

    public string ThemeValue => Settings.Theme.ToLowerInvariant();
    public bool IsSystemTheme => Settings.Theme == "System";
    public bool IsLightTheme => Settings.Theme == "Light";
    public bool IsDarkTheme => Settings.Theme == "Dark";

    public bool CleanJunk
    {
        get => Settings.OneClick.CleanJunk;
        set { Settings.OneClick.CleanJunk = value; Settings.Save(); Raise(); }
    }

    public bool TrimStartup
    {
        get => Settings.OneClick.TrimStartup;
        set { Settings.OneClick.TrimStartup = value; Settings.Save(); Raise(); }
    }

    public bool DisableOptionalServices
    {
        get => Settings.OneClick.DisableOptionalServices;
        set { Settings.OneClick.DisableOptionalServices = value; Settings.Save(); Raise(); }
    }

    public bool DisableOptionalTasks
    {
        get => Settings.OneClick.DisableOptionalTasks;
        set { Settings.OneClick.DisableOptionalTasks = value; Settings.Save(); Raise(); }
    }

    public bool RemoveBloatware
    {
        get => Settings.OneClick.RemoveBloatware;
        set { Settings.OneClick.RemoveBloatware = value; Settings.Save(); Raise(); }
    }

    public bool StorageMaintenance
    {
        get => Settings.OneClick.StorageMaintenance;
        set { Settings.OneClick.StorageMaintenance = value; Settings.Save(); Raise(); }
    }

    public bool CreateRestorePoint
    {
        get => Settings.CreateRestorePoint;
        set
        {
            Settings.CreateRestorePoint = value;
            Settings.Save();
            Raise();
        }
    }

    public bool ConfirmDestructive
    {
        get => Settings.ConfirmDestructive;
        set
        {
            Settings.ConfirmDestructive = value;
            Settings.Save();
            Raise();
        }
    }

    public bool IsElevated => Elevation.IsAdministrator;
    public string ElevationText => IsElevated
        ? "OptimizerPro starts as administrator: Windows asks once, at launch, instead of on every action."
        : "OptimizerPro is running as a standard user, so actions that need administrator rights are unavailable. Restart it to run elevated.";
    public bool CanElevate => !IsElevated && OperatingSystem.IsWindows();

    public string DataFolder => AppPaths.Root;
    public string VersionText => "optimiserpro " + AppInfo.Version + " · mit licensed · open source";

    public string PrivacyText =>
        "OptimizerPro has no servers. It makes no network requests for any feature, contains no analytics, advertising or crash reporting SDKs, " +
        "and requires no account. Every scan, measurement and change happens on this computer. Your settings and change history are stored only in " +
        "the local folder shown below.";

    public string SafetyText =>
        "Before a session of changes you can ask for a System Restore checkpoint. Registry values, service start types, startup entries and " +
        "scheduled tasks are journaled so they can be reversed from History. Application and file removals are permanent and are labelled that way " +
        "before you confirm them.";

    public void RefreshTheme() => RaiseAll(nameof(ThemeValue), nameof(IsSystemTheme), nameof(IsLightTheme), nameof(IsDarkTheme));

    public void ShowMessage(string message, bool isError) => SetStatus(message, isError);

    private void SetTheme(string theme)
    {
        Settings.Theme = theme;
        Settings.Save();

        if (Avalonia.Application.Current is { } app)
        {
            app.RequestedThemeVariant = theme switch
            {
                "Light" => Avalonia.Styling.ThemeVariant.Light,
                "Dark" => Avalonia.Styling.ThemeVariant.Dark,
                _ => Avalonia.Styling.ThemeVariant.Default,
            };
        }

        RefreshTheme();
        _main.RefreshElevation();
    }

    private async Task CreateShortcutAsync()
    {
        ClearStatus();
        IsBusy = true;
        try
        {
            var outcome = await _services.Shortcuts.CreateAsync().ConfigureAwait(true);
            SetStatus(outcome.Message, isError: !outcome.Success);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenDataFolder()
    {
        try
        {
            AppPaths.EnsureCreated();
            Process.Start(new ProcessStartInfo
            {
                FileName = DataFolder,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            SetStatus("Could not open the folder: " + ex.Message, isError: true);
        }
    }
}
