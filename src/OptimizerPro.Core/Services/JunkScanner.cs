using System.Text.RegularExpressions;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Measures how much space each junk category holds. Scanning never deletes or modifies
/// anything and never follows symbolic links or junctions.
/// </summary>
public sealed class JunkScanner
{
    private readonly IProgress<string>? _status;

    public JunkScanner(IProgress<string>? status = null)
    {
        _status = status;
    }

    public IReadOnlyList<JunkCategory> Categories => JunkRules.Build();

    public async Task<IReadOnlyList<JunkScanResult>> ScanAllAsync(
        IReadOnlyCollection<string> includedCategoryIds,
        IProgress<JunkScanResult>? perCategory = null,
        CancellationToken cancellationToken = default)
    {
        var results = new List<JunkScanResult>();
        foreach (var category in Categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _status?.Report($"Scanning {category.Name.ToLowerInvariant()}…");
            var result = await ScanAsync(category, cancellationToken).ConfigureAwait(false);
            result.IsSelected = includedCategoryIds.Contains(category.Id);
            results.Add(result);
            perCategory?.Report(result);
        }

        return results;
    }

    public Task<JunkScanResult> ScanAsync(JunkCategory category, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var result = new JunkScanResult { Category = category };

            if (category.RequiresAdmin && !Elevation.IsAdministrator)
            {
                result.SkippedEntirely = true;
                result.SkipReason = "Needs administrator rights";
                return result;
            }

            if (category.SpecialHandler == JunkRules.RecycleBinHandler)
            {
                ScanRecycleBin(result);
                return result;
            }

            foreach (var rule in category.Rules)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var root in PathPatterns.EnumerateRoots(rule.Root))
                {
                    MeasureRoot(result, rule, root, cancellationToken);
                }
            }

            return result;
        }, cancellationToken);
    }

    private static void MeasureRoot(JunkScanResult result, JunkRule rule, string root, CancellationToken cancellationToken)
    {
        var include = rule.Include.Select(PathPatterns.ToRegex).ToArray();
        var exclude = rule.Exclude.Select(PathPatterns.ToRegex).ToArray();
        var cutoff = rule.MinimumAge.HasValue ? DateTime.UtcNow - rule.MinimumAge.Value : (DateTime?)null;
        int warnings = 0;

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = !rule.TopLevelOnly,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
            ReturnSpecialDirectories = false,
        };

        try
        {
            if (!Directory.Exists(root)) return;

            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);
                if (include.Length > 0 && !PathPatterns.Matches(name, include)) continue;
                if (exclude.Length > 0 && PathPatterns.Matches(name, exclude)) continue;

                try
                {
                    var info = new FileInfo(path);
                    if (!info.Exists) continue;
                    if (cutoff.HasValue && info.LastWriteTimeUtc > cutoff.Value) continue;
                    result.Bytes += info.Length;
                    result.FileCount++;
                }
                catch (Exception ex)
                {
                    if (warnings++ < 3) result.Warnings.Add($"{name}: {ex.Message}");
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            result.Warnings.Add($"Access denied: {root}");
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"{root}: {ex.Message}");
        }
    }

    private static void ScanRecycleBin(JunkScanResult result)
    {
        if (!OperatingSystem.IsWindows())
        {
            result.SkippedEntirely = true;
            result.SkipReason = "Windows only";
            return;
        }

        long total = 0;
        int count = 0;

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady) continue;
            var bin = Path.Combine(drive.RootDirectory.FullName, "$Recycle.Bin");
            try
            {
                if (!Directory.Exists(bin)) continue;
                foreach (var file in Directory.EnumerateFiles(bin, "*", new EnumerationOptions
                         {
                             RecurseSubdirectories = true,
                             IgnoreInaccessible = true,
                             AttributesToSkip = FileAttributes.ReparsePoint,
                         }))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        total += info.Length;
                        if (info.Length > 0) count++;
                    }
                    catch
                    {
                        // Protected system entry; ignore.
                    }
                }
            }
            catch
            {
                // Access denied on this volume; keep the rest of the measurement.
            }
        }

        result.Bytes = total;
        result.FileCount = count;
    }
}
