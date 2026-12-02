using System.Text.Json.Serialization;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Finds installed Store/OEM applications, explains what each one does, and removes the
/// ones the user selects. Removal is per user by default (no elevation); the machine-wide
/// "provisioned" copy is a separate, clearly labelled administrator action.
/// </summary>
public sealed class DebloatService
{
    /// <summary>Never removable, whatever the catalog says. These are Windows itself.</summary>
    private static readonly string[] AlwaysProtectedPrefixes =
    {
        "Microsoft.WindowsStore",
        "Microsoft.StorePurchaseApp",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.SecHealthUI",
        "Microsoft.Windows.ShellExperienceHost",
        "Microsoft.Windows.StartMenuExperienceHost",
        "Microsoft.Windows.Search",
        "Microsoft.AAD.BrokerPlugin",
        "Microsoft.AccountsControl",
        "Microsoft.VCLibs",
        "Microsoft.NET.Native",
        "Microsoft.UI.Xaml",
        "Microsoft.Win32WebViewHost",
        "Microsoft.WindowsAppRuntime",
        "MicrosoftWindows.Client",
        "Microsoft.Services.Store.Engagement2",
        "Microsoft.HEVCVideoExtensions",
        "Microsoft.WebMediaExtensions",
        "Microsoft.WebpImageExtension",
        "Microsoft.HEIFImageExtension",
        "Microsoft.VP9VideoExtensions",
        "Microsoft.AV1VideoExtension",
        "Microsoft.MPEG2VideoExtension",
        "Microsoft.RawImageExtension",
    };

    /// <summary>Publishers that indicate manufacturer utilities rather than user software.</summary>
    private static readonly string[] OemKeywords =
    {
        "hp inc", "hewlett", "dell", "lenovo", "acer", "asus", "msi", "micro-star",
        "samsung", "toshiba", "dynabook", "gigabyte", "razer", "alienware", "avita",
        "chuwi", "medion", "vaio", "fujitsu", "panasonic", "huawei", "xiaomi",
    };

    private static readonly string[] ThirdPartyKeywords =
    {
        "mcafee", "norton", "avast", "avg", "webroot", "kaspersky", "expressvpn",
        "nordvpn", "surfshark", "dropbox", "wildtangent", "booking.com", "amazon.com",
        "adobe", "acrobat", "grammarly", "todo backup", "pc manager", "myasus",
    };

    private readonly IProcessRunner _runner;
    private readonly ChangeJournal _journal;

    public DebloatService(IProcessRunner runner, ChangeJournal journal)
    {
        _runner = runner;
        _journal = journal;
    }

    private sealed class AppxDto
    {
        [JsonPropertyName("Name")] public string? Name { get; set; }
        [JsonPropertyName("PackageFullName")] public string? PackageFullName { get; set; }
        [JsonPropertyName("PackageFamilyName")] public string? PackageFamilyName { get; set; }
        [JsonPropertyName("PublisherDisplayName")] public string? PublisherDisplayName { get; set; }
        [JsonPropertyName("InstallLocation")] public string? InstallLocation { get; set; }
        [JsonPropertyName("IsFramework")] public bool IsFramework { get; set; }
        [JsonPropertyName("NonRemovable")] public bool NonRemovable { get; set; }
    }

    public async Task<DebloatScanResult> ScanAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var result = new DebloatScanResult();

        if (!OperatingSystem.IsWindows())
        {
            result.Succeeded = false;
            result.Error = "Application removal is only available on Windows.";
            return result;
        }

        progress?.Report("Reading installed applications…");
        var script =
            "Get-AppxPackage | Where-Object { -not $_.IsFramework } | " +
            "Select-Object Name,PackageFullName,PackageFamilyName,PublisherDisplayName,InstallLocation,IsFramework,NonRemovable | " +
            "ConvertTo-Json -Compress -Depth 3";

        var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        if (!run.Success)
        {
            result.Succeeded = false;
            result.Error = run.Combined.Length > 0 ? run.Combined : "Could not read the installed application list.";
            return result;
        }

        var packages = PsJson.ParseList<AppxDto>(run.StdOut);
        var catalog = CatalogLoader.LoadBloatware();

        foreach (var package in packages)
        {
            if (string.IsNullOrWhiteSpace(package.Name) || string.IsNullOrWhiteSpace(package.PackageFullName)) continue;
            if (package.IsFramework) continue;

            var entry = catalog.Apps.FirstOrDefault(a => a.Matches(package.Name));
            var app = BuildInstalledApp(package, entry);

            if (!IsRemovalAllowed(package.Name, package.NonRemovable, catalog, out var reason))
            {
                app.IsRemovalAllowed = false;
                app.BlockedReason = reason;
            }

            result.Apps.Add(app);
        }

        // Measure install footprint for the catalogued apps only, in parallel and with a bound,
        // so the scan stays fast on machines with many packages.
        progress?.Report("Measuring application sizes…");
        var toMeasure = result.Apps.Where(a => a.IsKnown).Take(60).ToList();
        await Parallel.ForEachAsync(
            toMeasure,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
            (app, _) =>
            {
                var dto = packages.FirstOrDefault(p => p.PackageFullName == app.PackageFullName);
                app.EstimatedSizeBytes = MeasureInstallSize(dto?.InstallLocation);
                return ValueTask.CompletedTask;
            }).ConfigureAwait(false);

        result.Apps.Sort((a, b) =>
        {
            int known = b.IsKnown.CompareTo(a.IsKnown);
            return known != 0 ? known : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });

        result.Succeeded = true;
        progress?.Report($"Found {result.Apps.Count} applications.");
        return result;
    }

    private static InstalledApp BuildInstalledApp(AppxDto package, BloatAppEntry? entry)
    {
        var publisher = package.PublisherDisplayName ?? string.Empty;

        if (entry != null)
        {
            return new InstalledApp
            {
                PackageName = package.Name!,
                PackageFullName = package.PackageFullName!,
                PackageFamilyName = package.PackageFamilyName ?? string.Empty,
                DisplayName = entry.Name,
                Publisher = publisher,
                Category = entry.Category,
                Description = entry.Description,
                AfterRemoval = entry.AfterRemoval,
                Risk = entry.RiskLevel,
                IsFramework = package.IsFramework,
                IsNonRemovable = package.NonRemovable,
                IsKnown = true,
                IncludedByDefault = entry.IncludedByDefault && entry.RiskLevel == RiskLevel.Safe,
            };
        }

        var isOem = OemKeywords.Any(k => publisher.Contains(k, StringComparison.OrdinalIgnoreCase));
        var isThirdParty = ThirdPartyKeywords.Any(k =>
            publisher.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            package.Name!.Contains(k.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase));

        var category = isOem ? "Manufacturer software" : isThirdParty ? "Third-party software" : "Other installed apps";
        var description = isOem
            ? "Installed by the device manufacturer. Usually a support or update helper that duplicates Windows functionality."
            : isThirdParty
                ? "Third-party software bundled with this device or installed from the Store. Review it before removing."
                : "An installed Store application that is not in our catalogue. It may be something you use.";

        return new InstalledApp
        {
            PackageName = package.Name!,
            PackageFullName = package.PackageFullName!,
            PackageFamilyName = package.PackageFamilyName ?? string.Empty,
            DisplayName = FriendlyName(package.Name!),
            Publisher = publisher,
            Category = category,
            Description = description,
            Risk = RiskLevel.Caution,
            IsFramework = package.IsFramework,
            IsNonRemovable = package.NonRemovable,
            IsKnown = isOem || isThirdParty,
            IncludedByDefault = false,
        };
    }

    private static string FriendlyName(string packageName)
    {
        var name = packageName;
        var dot = name.LastIndexOf('.');
        if (dot >= 0 && dot < name.Length - 1) name = name[(dot + 1)..];
        return name.Replace("App", string.Empty, StringComparison.Ordinal).Trim() is { Length: > 0 } trimmed ? trimmed : packageName;
    }

    /// <summary>The single authority on whether a package may be removed.</summary>
    public static bool IsRemovalAllowed(string packageName, bool nonRemovable, BloatwareCatalog catalog, out string? reason)
    {
        reason = null;

        if (nonRemovable)
        {
            reason = "Windows marks this package as non-removable.";
            return false;
        }

        foreach (var prefix in AlwaysProtectedPrefixes)
        {
            if (packageName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                reason = "This package is part of Windows and must stay installed.";
                return false;
            }
        }

        var blocked = catalog.Protected.FirstOrDefault(p => p.Matches(packageName));
        if (blocked != null)
        {
            reason = string.IsNullOrWhiteSpace(blocked.Reason)
                ? "This package is required by Windows."
                : blocked.Reason;
            return false;
        }

        var entry = catalog.Apps.FirstOrDefault(a => a.Matches(packageName));
        if (entry is { RiskLevel: RiskLevel.Protected })
        {
            reason = "The catalogue marks this package as protected.";
            return false;
        }

        return true;
    }

    private static long MeasureInstallSize(string? installLocation)
    {
        if (string.IsNullOrWhiteSpace(installLocation) || !Directory.Exists(installLocation)) return 0;

        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(installLocation, "*", new EnumerationOptions
                     {
                         RecurseSubdirectories = true,
                         IgnoreInaccessible = true,
                         AttributesToSkip = FileAttributes.ReparsePoint,
                         MaxRecursionDepth = 8,
                     }))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch
                {
                    // Skip files that vanish or are locked.
                }

                if (total > 4L * 1024 * 1024 * 1024) break;
            }
        }
        catch
        {
            return total;
        }

        return total;
    }

    public async Task<OperationOutcome> RemoveAsync(InstalledApp app, bool allUsers, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return OperationOutcome.Fail("Application removal is only available on Windows.");
        }

        var catalog = CatalogLoader.LoadBloatware();
        if (!IsRemovalAllowed(app.PackageName, app.IsNonRemovable, catalog, out var reason))
        {
            return OperationOutcome.Fail(reason ?? "This application cannot be removed.");
        }

        if (allUsers && !Elevation.IsAdministrator)
        {
            return OperationOutcome.Fail("Removing for all users needs administrator rights.");
        }

        progress?.Report($"Removing {app.DisplayName}…");

        var script = allUsers
            ? $"$ErrorActionPreference='Stop'; Remove-AppxPackage -Package '{app.PackageFullName}' -AllUsers"
            : $"$ErrorActionPreference='Stop'; Remove-AppxPackage -Package '{app.PackageFullName}'";

        var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        if (!run.Success)
        {
            var error = run.Combined;
            return OperationOutcome.Fail($"{app.DisplayName} could not be removed.", error);
        }

        await _journal.RecordAsync(new ChangeRecord
        {
            Kind = ChangeKind.AppxPackageRemoved,
            Target = app.PackageFullName,
            Description = $"Removed {app.DisplayName}",
            PreviousValue = app.PackageFamilyName,
            Undoable = false,
            Note = "Reinstall from the Microsoft Store if needed.",
        }, cancellationToken).ConfigureAwait(false);

        return OperationOutcome.Ok($"{app.DisplayName} removed.");
    }

    /// <summary>
    /// Removes the machine-wide provisioned copy so the app does not return for new users.
    /// Administrator only, and always a separate explicit action.
    /// </summary>
    public async Task<OperationOutcome> RemoveProvisionedAsync(IEnumerable<string> packageNames, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Only available on Windows.");
        if (!Elevation.IsAdministrator) return OperationOutcome.Fail("Removing provisioned packages needs administrator rights.");

        var catalog = CatalogLoader.LoadBloatware();
        int removed = 0;
        var failures = new List<string>();

        foreach (var name in packageNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!IsRemovalAllowed(name, false, catalog, out _)) continue;
            progress?.Report($"Removing provisioned copy of {name}…");

            var script = $"Get-AppxProvisionedPackage -Online | Where-Object {{ $_.DisplayName -eq '{name}' }} | " +
                         "ForEach-Object { Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName }";
            var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
            if (run.Success) removed++;
            else failures.Add(name);
        }

        if (failures.Count > 0 && removed == 0)
        {
            return OperationOutcome.Fail("No provisioned packages could be removed.", string.Join(", ", failures));
        }

        return OperationOutcome.Ok($"{removed} provisioned package(s) removed.");
    }
}
