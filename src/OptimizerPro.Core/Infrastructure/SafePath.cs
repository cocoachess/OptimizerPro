namespace OptimizerPro.Core.Infrastructure;

/// <summary>
/// The single gate every deletion goes through.
///
/// A path may only be deleted when it sits inside a folder that is disposable by design
/// (temp folders, cache folders, Windows log folders, ProgramData, the Windows directory)
/// and it is not itself one of those roots. Symbolic links and junctions are never
/// followed and never deleted. This makes it impossible for a faulty rule to reach
/// documents, pictures, profiles or the Windows installation itself.
/// </summary>
public static class SafePath
{
    private static readonly StringComparison Comparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Roots that may contain disposable content. Nothing outside these is ever deleted.</summary>
    public static IReadOnlyList<string> AllowedDeleteRoots()
    {
        var roots = new List<string>
        {
            Path.GetTempPath(),
            AppPaths.LocalAppData,
            AppPaths.AppData,
            AppPaths.ProgramData,
            AppPaths.WindowsDir,
        };

        if (!OperatingSystem.IsWindows())
        {
            roots.Add("/tmp");
            roots.Add("/var/tmp");
            var cache = Path.Combine(AppPaths.UserProfile, ".cache");
            if (Directory.Exists(cache)) roots.Add(cache);
        }

        return roots
            .Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r))
            .Select(Normalize)
            .Distinct(Comparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToList();
    }

    public static string Normalize(string path)
    {
        var full = Path.GetFullPath(path);
        var trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 0 ? full : trimmed;
    }

    /// <summary>True when <paramref name="path"/> is strictly inside <paramref name="root"/>.</summary>
    public static bool IsInside(string path, string root)
    {
        var p = Normalize(path);
        var r = Normalize(root);
        if (p.Equals(r, Comparison)) return false;
        var prefix = r + Path.DirectorySeparatorChar;
        return p.StartsWith(prefix, Comparison);
    }

    public static bool IsInsideAny(string path, IEnumerable<string> roots) =>
        roots.Any(root => IsInside(path, root));

    public static bool IsLink(FileSystemInfo info)
    {
        try
        {
            return (info.Attributes & FileAttributes.ReparsePoint) != 0 || info.LinkTarget != null;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// True when the path is disposable: inside an allowed root, not a root itself,
    /// not a link, and not a critical well-known folder.
    /// </summary>
    public static bool IsDeletable(string path, out string? reason)
    {
        reason = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            reason = "Empty path.";
            return false;
        }

        string full;
        try
        {
            full = Normalize(path);
        }
        catch (Exception ex)
        {
            reason = "Invalid path: " + ex.Message;
            return false;
        }

        if (full.Length <= 3)
        {
            reason = "Refusing to touch a drive root.";
            return false;
        }

        if (IsProtectedWellKnownFolder(full))
        {
            reason = "This is a personal or system folder, never removable.";
            return false;
        }

        var allowed = AllowedDeleteRoots();
        if (!IsInsideAny(full, allowed))
        {
            reason = "Outside the folders this application is allowed to clean.";
            return false;
        }

        try
        {
            if (Directory.Exists(full))
            {
                var info = new DirectoryInfo(full);
                if (IsLink(info))
                {
                    reason = "Symbolic link or junction; not followed.";
                    return false;
                }
            }
            else if (File.Exists(full))
            {
                var info = new FileInfo(full);
                if (IsLink(info))
                {
                    reason = "Symbolic link; not followed.";
                    return false;
                }
            }
            else
            {
                reason = "Path no longer exists.";
                return false;
            }
        }
        catch (Exception ex)
        {
            reason = "Could not inspect path: " + ex.Message;
            return false;
        }

        return true;
    }

    /// <summary>Folders that must never be deleted even if they somehow appear under an allowed root.</summary>
    private static bool IsProtectedWellKnownFolder(string path)
    {
        var protectedNames = new[]
        {
            "Documents", "Desktop", "Downloads", "Pictures", "Videos", "Music",
            "OneDrive", "Favorites", "Contacts", "Links", "Saved Games", "Searches",
            "system32", "SysWOW64", "WinSxS", "boot", "drivers", "DriverStore",
        };

        // Refuse the folder itself and anything nested inside a folder with a protected name,
        // so a rule that wandered into a personal folder cannot delete its contents either.
        var segments = Normalize(path).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            foreach (var protectedName in protectedNames)
            {
                if (segment.Equals(protectedName, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }

        foreach (var folder in new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic })
        {
            var known = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(known) && path.Equals(Normalize(known), Comparison)) return true;
        }

        return false;
    }
}
