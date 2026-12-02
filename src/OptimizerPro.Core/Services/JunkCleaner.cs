using System.Runtime.InteropServices;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Deletes the files a category owns. Every single path passes through <see cref="SafePath"/>
/// before deletion, re-validating the rule at deletion time so a stale scan result can never
/// reach something it should not.
/// </summary>
public sealed class JunkCleaner
{
    private const int MaxErrorsReported = 6;

    public async Task<JunkCleanResult> CleanAsync(JunkCategory category, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var result = new JunkCleanResult { CategoryId = category.Id, CategoryName = category.Name };

            if (category.RequiresAdmin && !Elevation.IsAdministrator)
            {
                result.Note = "Skipped: needs administrator rights.";
                return result;
            }

            if (category.SpecialHandler == JunkRules.RecycleBinHandler)
            {
                CleanRecycleBin(result);
                return result;
            }

            foreach (var rule in category.Rules)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var root in PathPatterns.EnumerateRoots(rule.Root))
                {
                    CleanRoot(result, rule, root, cancellationToken);
                }
            }

            return result;
        }, cancellationToken).ConfigureAwait(false);
    }

    private static void CleanRoot(JunkCleanResult result, JunkRule rule, string root, CancellationToken cancellationToken)
    {
        var include = rule.Include.Select(PathPatterns.ToRegex).ToArray();
        var exclude = rule.Exclude.Select(PathPatterns.ToRegex).ToArray();
        var cutoff = rule.MinimumAge.HasValue ? DateTime.UtcNow - rule.MinimumAge.Value : (DateTime?)null;

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = !rule.TopLevelOnly,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
            ReturnSpecialDirectories = false,
        };

        var directories = new List<string>();

        try
        {
            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);
                if (include.Length > 0 && !PathPatterns.Matches(name, include)) continue;
                if (exclude.Length > 0 && PathPatterns.Matches(name, exclude)) continue;

                if (!SafePath.IsDeletable(path, out var reason))
                {
                    result.FilesSkipped++;
                    if (result.Errors.Count < MaxErrorsReported && reason != null && !reason.Contains("no longer exists", StringComparison.Ordinal))
                    {
                        result.Errors.Add($"{name}: {reason}");
                    }
                    continue;
                }

                long length;
                try
                {
                    var info = new FileInfo(path);
                    if (!info.Exists) continue;
                    if (cutoff.HasValue && info.LastWriteTimeUtc > cutoff.Value) continue;
                    length = info.Length;
                }
                catch
                {
                    result.FilesSkipped++;
                    continue;
                }

                try
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                    result.FilesDeleted++;
                    result.BytesFreed += length;
                    directories.Add(Path.GetDirectoryName(path) ?? root);
                }
                catch (UnauthorizedAccessException)
                {
                    result.FilesSkipped++;
                }
                catch (IOException)
                {
                    // File is in use by a running program — the expected, harmless case.
                    result.FilesSkipped++;
                }
                catch (Exception ex)
                {
                    result.FilesSkipped++;
                    if (result.Errors.Count < MaxErrorsReported) result.Errors.Add($"{name}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            if (result.Errors.Count < MaxErrorsReported) result.Errors.Add($"{root}: {ex.Message}");
        }

        // Remove folders that are now empty, deepest first. The rule root itself always stays.
        if (!rule.TopLevelOnly)
        {
            foreach (var dir in directories.Distinct().OrderByDescending(d => d.Length))
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    if (!SafePath.IsDeletable(dir, out _)) continue;
                    if (SafePath.Normalize(dir).Equals(SafePath.Normalize(root), StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                    {
                        Directory.Delete(dir);
                    }
                }
                catch
                {
                    // Not empty or in use; leave it.
                }
            }
        }
    }

    private static void CleanRecycleBin(JunkCleanResult result)
    {
        if (!OperatingSystem.IsWindows())
        {
            result.Note = "Only available on Windows.";
            return;
        }

        var scanner = new JunkScanner();
        var before = scanner.ScanAsync(JunkRules.Find(JunkRules.RecycleBinHandler)!).GetAwaiter().GetResult();

        try
        {
            var code = NativeMethods.SHEmptyRecycleBin(IntPtr.Zero, null,
                NativeMethods.SherbNoConfirmation | NativeMethods.SherbNoProgressUi | NativeMethods.SherbNoSound);

            if (code == 0 || code == unchecked((int)0x8000FFFF))
            {
                result.BytesFreed = before.Bytes;
                result.FilesDeleted = before.FileCount;
                result.Note = before.FileCount == 0 ? "Recycle Bin was already empty." : "Recycle Bin emptied.";
            }
            else
            {
                result.Errors.Add($"Windows returned 0x{code:X8} while emptying the Recycle Bin.");
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add(ex.Message);
        }
    }
}
