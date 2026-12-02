using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;
using Xunit;

namespace OptimizerPro.Core.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void Bloatware_catalog_loads_with_descriptions()
    {
        var catalog = CatalogLoader.LoadBloatware();
        Assert.True(catalog.Apps.Count > 30);

        foreach (var app in catalog.Apps)
        {
            Assert.False(string.IsNullOrWhiteSpace(app.Package));
            Assert.False(string.IsNullOrWhiteSpace(app.Name));
            Assert.False(string.IsNullOrWhiteSpace(app.Description));
            Assert.False(string.IsNullOrWhiteSpace(app.Category));
        }
    }

    [Theory]
    [InlineData("Microsoft.WindowsStore")]
    [InlineData("Microsoft.DesktopAppInstaller")]
    [InlineData("Microsoft.SecHealthUI")]
    [InlineData("Microsoft.VCLibs.140.00")]
    [InlineData("Microsoft.UI.Xaml.CBS")]
    [InlineData("Microsoft.Windows.ShellExperienceHost")]
    public void Windows_components_can_never_be_removed(string package)
    {
        var catalog = CatalogLoader.LoadBloatware();
        Assert.False(DebloatService.IsRemovalAllowed(package, false, catalog, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Theory]
    [InlineData("Microsoft.BingWeather")]
    [InlineData("Microsoft.MicrosoftSolitaireCollection")]
    [InlineData("king.com.CandyCrushSaga")]
    public void Catalogued_bloatware_is_removable(string package)
    {
        var catalog = CatalogLoader.LoadBloatware();
        Assert.True(DebloatService.IsRemovalAllowed(package, false, catalog, out _));
    }

    [Fact]
    public void Non_removable_packages_are_always_blocked()
    {
        var catalog = CatalogLoader.LoadBloatware();
        Assert.False(DebloatService.IsRemovalAllowed("Some.Unknown.App", nonRemovable: true, catalog, out _));
    }

    [Fact]
    public void Prefix_rules_match_by_prefix()
    {
        var entry = new BloatAppEntry { Package = "Contoso.App*", Name = "Contoso", Description = "d" };
        Assert.True(entry.Matches("Contoso.App1234"));
        Assert.False(entry.Matches("Unrelated.Package"));

        // The protected list uses the same prefix mechanism for runtime frameworks.
        var catalog = CatalogLoader.LoadBloatware();
        var prefixProtected = catalog.Protected.First(p => p.Package.EndsWith('*'));
        Assert.True(prefixProtected.Matches(prefixProtected.Package.TrimEnd('*') + "99"));
    }

    [Fact]
    public void Service_catalog_only_contains_explainable_entries()
    {
        var catalog = CatalogLoader.LoadServices();
        Assert.True(catalog.Services.Count > 15);

        foreach (var service in catalog.Services)
        {
            Assert.False(string.IsNullOrWhiteSpace(service.Description));
            Assert.Contains(service.RiskLevel, new[] { RiskLevel.Safe, RiskLevel.Caution });
            Assert.DoesNotContain(service.Name, ProtectedComponents.Services.Keys);
        }
    }

    [Fact]
    public void Critical_services_are_protected()
    {
        foreach (var name in new[] { "wuauserv", "WinDefend", "mpssvc", "Dnscache", "RpcSs", "EventLog", "AudioSrv" })
        {
            Assert.True(ProtectedComponents.IsProtected(name, out var reason), name);
            Assert.False(string.IsNullOrWhiteSpace(reason));
        }
    }

    [Fact]
    public void Task_catalog_targets_only_optional_tasks()
    {
        var catalog = CatalogLoader.LoadTasks();
        Assert.NotEmpty(catalog.Tasks);

        foreach (var task in catalog.Tasks)
        {
            Assert.StartsWith("\\Microsoft\\Windows\\", task.FullName);
            Assert.DoesNotContain("UpdateOrchestrator", task.FullName);
            Assert.DoesNotContain("Servicing", task.FullName);
            Assert.DoesNotContain("Defrag", task.FullName);
            Assert.False(string.IsNullOrWhiteSpace(task.Description));
        }
    }
}
