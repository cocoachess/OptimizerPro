using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;
using Xunit;

namespace OptimizerPro.Core.Tests;

public sealed class JunkEngineTests
{
    private static (string Root, JunkCategory Category) BuildFixture()
    {
        var root = Path.Combine(Path.GetTempPath(), "optimizerpro-junk", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "nested"));

        File.WriteAllBytes(Path.Combine(root, "a.tmp"), new byte[2048]);
        File.WriteAllBytes(Path.Combine(root, "nested", "b.tmp"), new byte[1024]);
        File.WriteAllText(Path.Combine(root, "keep.log"), "not part of the rule");

        var category = new JunkCategory
        {
            Id = "test",
            Name = "Test",
            Description = "test",
            WhatItTouches = "test",
            Rules = new[]
            {
                new JunkRule { Root = root, Include = new[] { "*.tmp" } },
            },
        };

        return (root, category);
    }

    [Fact]
    public async Task Scan_counts_only_matching_files()
    {
        var (root, category) = BuildFixture();
        try
        {
            var result = await new JunkScanner().ScanAsync(category);
            Assert.Equal(2, result.FileCount);
            Assert.Equal(3072, result.Bytes);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Clean_removes_only_matching_files_and_reports_bytes()
    {
        var (root, category) = BuildFixture();
        try
        {
            var result = await new JunkCleaner().CleanAsync(category);

            Assert.Equal(2, result.FilesDeleted);
            Assert.Equal(3072, result.BytesFreed);
            Assert.False(File.Exists(Path.Combine(root, "a.tmp")));
            Assert.False(File.Exists(Path.Combine(root, "nested", "b.tmp")));
            Assert.True(File.Exists(Path.Combine(root, "keep.log")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Clean_skips_files_younger_than_the_minimum_age()
    {
        var root = Path.Combine(Path.GetTempPath(), "optimizerpro-age", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "fresh.tmp"), "fresh");

        var category = new JunkCategory
        {
            Id = "age",
            Name = "Age",
            Description = "test",
            WhatItTouches = "test",
            Rules = new[] { new JunkRule { Root = root, MinimumAge = TimeSpan.FromDays(1) } },
        };

        try
        {
            var result = await new JunkCleaner().CleanAsync(category);
            Assert.Equal(0, result.FilesDeleted);
            Assert.True(File.Exists(Path.Combine(root, "fresh.tmp")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Every_category_is_unique_and_explains_itself()
    {
        var categories = JunkRules.Build();
        Assert.NotEmpty(categories);
        Assert.Equal(categories.Count, categories.Select(c => c.Id).Distinct().Count());

        foreach (var category in categories)
        {
            Assert.False(string.IsNullOrWhiteSpace(category.Name));
            Assert.False(string.IsNullOrWhiteSpace(category.Description));
            Assert.False(string.IsNullOrWhiteSpace(category.WhatItTouches));

            if (category.SpecialHandler == null)
            {
                Assert.NotEmpty(category.Rules);
            }

            foreach (var rule in category.Rules)
            {
                // No rule may point at a personal folder or a drive root.
                var lower = rule.Root.ToLowerInvariant();
                Assert.DoesNotContain("documents", lower);
                Assert.DoesNotContain("desktop", lower);
                Assert.DoesNotContain("downloads", lower);
                Assert.DoesNotContain("passwords", lower);
                Assert.DoesNotContain("cookies", lower);
            }
        }
    }

    [Fact]
    public void Browser_rules_never_target_profile_data()
    {
        var browser = JunkRules.Find("browser-cache")!;
        foreach (var rule in browser.Rules)
        {
            var lower = rule.Root.ToLowerInvariant();
            Assert.DoesNotContain("user data\\*\\cookies", lower);
            Assert.DoesNotContain("login data", lower);
            Assert.DoesNotContain("history", lower);
            Assert.DoesNotContain("web data", lower);
            Assert.DoesNotContain("sessions", lower);
        }
    }
}
