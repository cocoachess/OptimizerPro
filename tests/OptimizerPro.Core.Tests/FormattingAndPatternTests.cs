using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using Xunit;

namespace OptimizerPro.Core.Tests;

public sealed class FormattingAndPatternTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(1610612736, "1.5 GB")]
    [InlineData(1209462790553, "1.1 TB")]
    public void Bytes_are_formatted_with_binary_units(long bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.Format(bytes));
    }

    [Fact]
    public void Percentages_handle_zero_totals()
    {
        Assert.Equal(0, Percent.Of(10, 0));
        Assert.Equal(50, Percent.Of(10, 20));
    }

    [Fact]
    public void Wildcard_roots_expand_to_matching_directories()
    {
        var root = Path.Combine(Path.GetTempPath(), "optimizerpro-glob", Guid.NewGuid().ToString("n"));
        var profileA = Path.Combine(root, "Profile A", "Cache");
        var profileB = Path.Combine(root, "Profile B", "Cache");
        var other = Path.Combine(root, "Other", "Cache");
        Directory.CreateDirectory(profileA);
        Directory.CreateDirectory(profileB);
        Directory.CreateDirectory(other);

        try
        {
            var matches = PathPatterns.EnumerateRoots(Path.Combine(root, "*", "Cache")).ToList();
            Assert.Equal(3, matches.Count);
            Assert.Contains(matches, m => m.Contains("Profile A", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Missing_wildcard_roots_return_nothing()
    {
        var missing = Path.Combine(Path.GetTempPath(), "optimizerpro-missing-" + Guid.NewGuid().ToString("n"), "*", "Cache");
        Assert.Empty(PathPatterns.EnumerateRoots(missing));
    }

    [Fact]
    public void Glob_patterns_are_case_insensitive()
    {
        var regex = PathPatterns.ToRegex("thumbcache_*.db");
        Assert.True(regex.IsMatch("THUMBCACHE_128.DB"));
        Assert.True(regex.IsMatch("thumbcache_32.db"));
        Assert.False(regex.IsMatch("thumbcache_32.txt"));
    }

    [Fact]
    public void IsInside_requires_a_real_child()
    {
        var root = Path.GetTempPath();
        Assert.True(SafePath.IsInside(Path.Combine(root, "child"), root));
        Assert.False(SafePath.IsInside(root, root));
    }
}
