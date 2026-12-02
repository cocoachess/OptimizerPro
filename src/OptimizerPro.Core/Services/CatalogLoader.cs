using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>Loads the embedded, human-reviewed catalogs.</summary>
public static class CatalogLoader
{
    private static readonly Lazy<string> BloatwareJson = new(() => Read("bloatware.json"));
    private static readonly Lazy<string> ServicesJson = new(() => Read("services.json"));
    private static readonly Lazy<string> TasksJson = new(() => Read("tasks.json"));

    private static string Read(string name)
    {
        var assembly = typeof(CatalogLoader).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(name, StringComparison.OrdinalIgnoreCase));
        if (resource == null) return "{}";
        using var stream = assembly.GetManifestResourceStream(resource);
        if (stream == null) return "{}";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static BloatwareCatalog LoadBloatware() =>
        Infrastructure.Json.Read<BloatwareCatalog>(BloatwareJson.Value) ?? new BloatwareCatalog();

    public static ServiceCatalog LoadServices() =>
        Infrastructure.Json.Read<ServiceCatalog>(ServicesJson.Value) ?? new ServiceCatalog();

    public static TaskCatalog LoadTasks() =>
        Infrastructure.Json.Read<TaskCatalog>(TasksJson.Value) ?? new TaskCatalog();

    internal static RiskLevel ParseRisk(string? value) => value?.ToLowerInvariant() switch
    {
        "safe" => RiskLevel.Safe,
        "protected" => RiskLevel.Protected,
        _ => RiskLevel.Caution,
    };
}

public sealed class BloatwareCatalog
{
    public List<BloatAppEntry> Apps { get; set; } = new();
    public List<ProtectedPackage> Protected { get; set; } = new();
}

public sealed class BloatAppEntry
{
    public string Package { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Microsoft";
    public string Description { get; set; } = string.Empty;
    public string Risk { get; set; } = "Caution";
    public string? AfterRemoval { get; set; }
    public string? Publisher { get; set; }
    public bool IncludedByDefault { get; set; }

    public RiskLevel RiskLevel => CatalogLoader.ParseRisk(Risk);

    /// <summary>Matches a package name, supporting a trailing "*" prefix rule.</summary>
    public bool Matches(string packageName) =>
        Package.EndsWith('*')
            ? packageName.StartsWith(Package[..^1], StringComparison.OrdinalIgnoreCase)
            : packageName.Equals(Package, StringComparison.OrdinalIgnoreCase);
}

public sealed class ProtectedPackage
{
    public string Package { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;

    public bool Matches(string packageName) =>
        Package.EndsWith('*')
            ? packageName.StartsWith(Package[..^1], StringComparison.OrdinalIgnoreCase)
            : packageName.Equals(Package, StringComparison.OrdinalIgnoreCase);
}

public sealed class ServiceCatalog
{
    public List<ServiceEntry> Services { get; set; } = new();
}

public sealed class ServiceEntry
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Optional";
    public string Risk { get; set; } = "Caution";
    public string RecommendedStartType { get; set; } = "Disabled";
    public string? Recommendation { get; set; }
    public bool IncludedByDefault { get; set; }

    public RiskLevel RiskLevel => CatalogLoader.ParseRisk(Risk);
}

public sealed class TaskCatalog
{
    public List<TaskEntry> Tasks { get; set; } = new();
}

public sealed class TaskEntry
{
    public string Path { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Optional";
    public string Risk { get; set; } = "Caution";
    public string? Recommendation { get; set; }
    public bool IncludedByDefault { get; set; }

    public RiskLevel RiskLevel => CatalogLoader.ParseRisk(Risk);
    public string FullName => Path.EndsWith('\\') ? Path + Name : Path + "\\" + Name;
}
