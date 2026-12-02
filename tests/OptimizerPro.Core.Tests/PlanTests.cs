using OptimizerPro.Core.Models;
using OptimizerPro.Core.Services;
using OptimizerPro.Core.Storage;
using Xunit;

namespace OptimizerPro.Core.Tests;

public sealed class PlanTests
{
    [Fact]
    public async Task Plan_only_contains_safe_junk_categories()
    {
        var services = new AppServices(new AppSettings());
        var options = new OneClickOptions
        {
            CleanJunk = true,
            DisableOptionalServices = false,
            DisableOptionalTasks = false,
            TrimStartup = false,
            RemoveBloatware = false,
            StorageMaintenance = false,
        };

        var plan = await services.Optimizer.BuildPlanAsync(options);

        foreach (var item in plan.Items.Where(i => i.Kind == "junk"))
        {
            var category = Assert.IsType<JunkCategory>(item.Payload);
            Assert.Equal(RiskLevel.Safe, category.Risk);
            Assert.NotEqual(JunkRules.RecycleBinHandler, category.SpecialHandler);
        }

        // Only junk was requested, so nothing else may appear.
        Assert.All(plan.Items, item => Assert.Equal("junk", item.Kind));
    }

    [Fact]
    public async Task Plan_estimates_are_measured_not_invented()
    {
        var services = new AppServices(new AppSettings());
        var plan = await services.Optimizer.BuildPlanAsync(new OneClickOptions { CleanJunk = true });

        Assert.All(plan.Items, item => Assert.True(item.EstimatedBytes > 0));
        Assert.True(plan.EstimatedBytes >= plan.Items.Sum(i => i.EstimatedBytes));
    }

    [Fact]
    public async Task Empty_options_produce_an_empty_plan()
    {
        var services = new AppServices(new AppSettings());
        var plan = await services.Optimizer.BuildPlanAsync(new OneClickOptions
        {
            CleanJunk = false,
            DisableOptionalServices = false,
            DisableOptionalTasks = false,
            TrimStartup = false,
            RemoveBloatware = false,
            StorageMaintenance = false,
        });

        // A restore point may be offered depending on the platform; nothing else should be.
        Assert.All(plan.Items, item => Assert.Equal("restore", item.Kind));
    }

    [Fact]
    public async Task Journal_records_and_reports_undone_changes()
    {
        var journal = new ChangeJournal();
        var record = new ChangeRecord
        {
            Kind = ChangeKind.ServiceStartupType,
            Target = "DiagTrack",
            Description = "Test record",
            PreviousValue = "Automatic",
            AppliedValue = "Disabled",
        };

        await journal.RecordAsync(record);
        Assert.Contains(journal.Records, r => r.Id == record.Id);

        await journal.MarkUndoneAsync(record.Id);
        Assert.True(journal.Records.First(r => r.Id == record.Id).Undone);
    }

    [Fact]
    public void Systems_monitor_returns_a_reading()
    {
        var monitor = new SystemMonitor();
        monitor.Sample();
        var snapshot = monitor.Sample();

        Assert.InRange(snapshot.MemoryPercent, 0, 100);
        Assert.InRange(snapshot.DiskUsagePercent, 0, 100);
        Assert.True(snapshot.MemoryTotalBytes > 0);
    }

    [Fact]
    public void Device_description_is_populated()
    {
        var device = SystemMonitor.DescribeMachine();
        Assert.False(string.IsNullOrWhiteSpace(device.OperatingSystem));
        Assert.True(device.LogicalProcessors > 0);
    }
}
