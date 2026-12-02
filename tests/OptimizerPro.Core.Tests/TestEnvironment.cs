using System.Runtime.CompilerServices;

namespace OptimizerPro.Core.Tests;

internal static class TestEnvironment
{
    /// <summary>
    /// Keeps the journal and settings the tests write out of the real user profile.
    /// </summary>
    [ModuleInitializer]
    internal static void Initialise()
    {
        var folder = Path.Combine(Path.GetTempPath(), "optimizerpro-tests-data");
        Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable("OPTIMIZERPRO_DATA_DIR", folder);
    }
}
