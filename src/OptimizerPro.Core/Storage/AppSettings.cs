using System.Text.Json;
using OptimizerPro.Core.Infrastructure;

namespace OptimizerPro.Core.Storage;

/// <summary>Which operations the one-click Optimize button performs.</summary>
public sealed class OneClickOptions
{
    public bool CleanJunk { get; set; } = true;
    public bool TrimStartup { get; set; } = false;
    public bool DisableOptionalServices { get; set; } = true;
    public bool DisableOptionalTasks { get; set; } = true;
    public bool RemoveBloatware { get; set; } = false;
    public bool StorageMaintenance { get; set; } = false;
}

public sealed class AppSettings
{
    /// <summary>"System", "Light" or "Dark".</summary>
    public string Theme { get; set; } = "System";

    /// <summary>Create a System Restore checkpoint before the first change of a session.</summary>
    public bool CreateRestorePoint { get; set; } = true;

    /// <summary>Warn before touching the Recycle Bin, which cannot be undone.</summary>
    public bool ConfirmDestructive { get; set; } = true;

    public OneClickOptions OneClick { get; set; } = new();

    /// <summary>Junk categories the user has chosen to leave out of one-click.</summary>
    public List<string> ExcludedJunkCategories { get; set; } = new();

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile);
                return JsonSerializer.Deserialize<AppSettings>(json, Json.Options) ?? new AppSettings();
            }
        }
        catch
        {
            // Corrupt settings must never block startup; fall back to defaults.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            AppPaths.EnsureCreated();
            File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(this, Json.Options));
        }
        catch
        {
            // Losing a preference is not worth interrupting the user.
        }
    }
}
