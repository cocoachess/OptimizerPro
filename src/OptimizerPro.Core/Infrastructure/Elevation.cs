using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace OptimizerPro.Core.Infrastructure;

/// <summary>
/// Elevation helpers. The application always starts unelevated; only individual
/// operations that genuinely need administrator rights ask for it.
/// </summary>
public static class Elevation
{
    public static bool IsAdministrator
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>Relaunches the current executable elevated, keeping the original arguments.</summary>
    public static bool TryRelaunchElevated(out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Administrator elevation is only available on Windows.";
            return false;
        }

        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                error = "Could not determine the application path.";
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas",
            };

            foreach (var arg in Environment.GetCommandLineArgs().Skip(1))
            {
                startInfo.ArgumentList.Add(arg);
            }

            Process.Start(startInfo);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
