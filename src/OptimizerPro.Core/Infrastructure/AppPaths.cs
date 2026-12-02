namespace OptimizerPro.Core.Infrastructure;

/// <summary>
/// All local file locations used by the application. Everything lives under the user's
/// local app data folder; nothing is stored anywhere else and nothing leaves the device.
/// </summary>
public static class AppPaths
{
    /// <summary>
    /// Every file the application writes lives here. An override is honoured only so that tests
    /// and development harnesses can point it at a scratch folder; normal runs always use the
    /// user's local app data folder.
    /// </summary>
    public static string Root
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable("OPTIMIZERPRO_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OptimizerPro");
        }
    }

    public static string JournalDir => Path.Combine(Root, "journal");
    public static string JournalFile => Path.Combine(JournalDir, "changes.json");

    public static string LogDir => Path.Combine(Root, "logs");
    public static string SettingsFile => Path.Combine(Root, "settings.json");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(JournalDir);
        Directory.CreateDirectory(LogDir);
    }

    /// <summary>Expands environment variables and normalises a path.</summary>
    public static string Expand(string path)
    {
        var expanded = Environment.ExpandEnvironmentVariables(path);
        return Path.GetFullPath(expanded);
    }

    public static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static string UserProfile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static string ProgramData => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    public static string WindowsDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
}
