using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Puts a shortcut to this executable on the desktop. The shell link points at the executable
/// itself and borrows its icon, so the shortcut keeps working if the app is moved only once it
/// has been updated; deleting the shortcut removes nothing else.
/// </summary>
public sealed class DesktopShortcutService
{
    private const string ShortcutName = "OptimizerPro";

    private readonly IProcessRunner _runner;

    public DesktopShortcutService(IProcessRunner runner)
    {
        _runner = runner;
    }

    public async Task<OperationOutcome> CreateAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Desktop shortcuts are only available on Windows.");

        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            return OperationOutcome.Fail("The path to this executable could not be determined.");
        }

        var folder = Path.GetDirectoryName(executable) ?? string.Empty;

        var script =
            "$ErrorActionPreference='Stop'; " +
            "$desktop=[Environment]::GetFolderPath('Desktop'); " +
            "if (-not $desktop) { throw 'The desktop folder could not be found.' }; " +
            $"$path=Join-Path $desktop '{ShortcutName}.lnk'; " +
            "$shell=New-Object -ComObject WScript.Shell; " +
            "$link=$shell.CreateShortcut($path); " +
            $"$link.TargetPath='{Escape(executable)}'; " +
            $"$link.WorkingDirectory='{Escape(folder)}'; " +
            $"$link.IconLocation='{Escape(executable)},0'; " +
            "$link.Description='OptimizerPro - Windows 11 optimiser'; " +
            "$link.Save(); " +
            "Write-Output $path";

        var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
        if (!run.Success)
        {
            return OperationOutcome.Fail(
                "Windows could not create the shortcut" + Reason(run.Combined) + ".",
                run.Combined);
        }

        var created = run.Combined.Trim();
        return OperationOutcome.Ok(created.Length > 0
            ? $"Desktop shortcut created: {created}"
            : $"Desktop shortcut created: {ShortcutName}.lnk");
    }

    private static string Reason(string detail)
    {
        foreach (var line in detail.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0) return ": " + trimmed;
        }

        return string.Empty;
    }

    private static string Escape(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
