using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Storage;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Single composition root. The UI never constructs services itself, which keeps the
/// dependency graph obvious and the components independently testable.
/// </summary>
public sealed class AppServices
{
    public AppSettings Settings { get; }
    public ChangeJournal Journal { get; }
    public Infrastructure.IProcessRunner Runner { get; }

    public SystemMonitor Monitor { get; }
    public JunkScanner JunkScanner { get; }
    public JunkCleaner JunkCleaner { get; }
    public DebloatService Debloat { get; }
    public StartupService Startup { get; }
    public ServiceOptimizer Services { get; }
    public ScheduledTaskOptimizer Tasks { get; }
    public StorageAnalyzer Storage { get; }
    public RestorePointService RestorePoints { get; }
    public DesktopShortcutService Shortcuts { get; }
    public UndoService Undo { get; }
    public OptimizationRunner Optimizer { get; }

    public AppServices(AppSettings settings)
    {
        AppPaths.EnsureCreated();
        Settings = settings;
        Journal = new ChangeJournal();
        Runner = new Infrastructure.ProcessRunner();

        Monitor = new SystemMonitor();
        JunkScanner = new JunkScanner();
        JunkCleaner = new JunkCleaner();
        Debloat = new DebloatService(Runner, Journal);
        Startup = new StartupService(Journal);
        Services = new ServiceOptimizer(Runner, Journal);
        Tasks = new ScheduledTaskOptimizer(Runner, Journal);
        Storage = new StorageAnalyzer(Runner);
        RestorePoints = new RestorePointService(Runner, Journal);
        Shortcuts = new DesktopShortcutService(Runner);
        Undo = new UndoService(Runner, Journal);
        Optimizer = new OptimizationRunner(settings, JunkScanner, JunkCleaner, Debloat, Startup, Services, Tasks, Storage, RestorePoints);
    }

    public static AppServices Create() => new(AppSettings.Load());
}
