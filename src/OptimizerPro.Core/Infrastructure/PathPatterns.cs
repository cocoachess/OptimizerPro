using System.Text.RegularExpressions;

namespace OptimizerPro.Core.Infrastructure;

/// <summary>Small glob helpers used by the junk rules (a single "*" path segment plus file name patterns).</summary>
public static class PathPatterns
{
    /// <summary>
    /// Expands a root that contains at most one wildcard segment, e.g.
    /// "%LOCALAPPDATA%\Google\Chrome\User Data\*\Cache".
    /// </summary>
    public static IEnumerable<string> EnumerateRoots(string rootPattern)
    {
        string expanded;
        try
        {
            expanded = AppPaths.Expand(rootPattern);
        }
        catch
        {
            yield break;
        }

        var segments = expanded.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        int wildcardIndex = Array.FindIndex(segments, s => s.Contains('*', StringComparison.Ordinal) || s.Contains('?', StringComparison.Ordinal));
        if (wildcardIndex < 0)
        {
            if (Directory.Exists(expanded)) yield return expanded;
            yield break;
        }

        var parent = string.Join(Path.DirectorySeparatorChar, segments.Take(wildcardIndex));
        var parentPath = OperatingSystem.IsWindows() ? parent : "/" + parent;
        if (!Directory.Exists(parentPath)) yield break;

        var rest = segments.Skip(wildcardIndex + 1).ToArray();
        var matcher = ToRegex(segments[wildcardIndex]);

        string[] children;
        try
        {
            children = Directory.GetDirectories(parentPath);
        }
        catch
        {
            yield break;
        }

        foreach (var child in children)
        {
            if (!matcher.IsMatch(Path.GetFileName(child))) continue;
            var candidate = rest.Length == 0 ? child : Path.Combine(child, Path.Combine(rest));
            if (Directory.Exists(candidate)) yield return candidate;
        }
    }

    public static Regex ToRegex(string pattern)
    {
        var escaped = Regex.Escape(pattern).Replace("\\*", ".*", StringComparison.Ordinal).Replace("\\?", ".", StringComparison.Ordinal);
        return new Regex("^" + escaped + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public static bool Matches(string fileName, IReadOnlyList<Regex> patterns) =>
        patterns.Count == 0 || patterns.Any(p => p.IsMatch(fileName));
}
