using System.Diagnostics;
using System.Text;

namespace OptimizerPro.Core.Infrastructure;

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut)
{
    public bool Success => ExitCode == 0 && !TimedOut;
    public string Combined => string.Join(Environment.NewLine,
        new[] { StdOut.Trim(), StdErr.Trim() }.Where(s => s.Length > 0));
}

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>Runs PowerShell with no profile, no window and no policy interference.</summary>
    Task<ProcessResult> PowerShellAsync(string script, TimeSpan? timeout = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Minimal process wrapper. Used only for Windows-native command line tools
/// (sc.exe, schtasks.exe, powershell.exe, optimise-volume) that have no stable managed API.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public static readonly ProcessRunner Shared = new();

    public async Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return new ProcessResult(-1, string.Empty, $"Could not start {fileName}.", false);
            }
        }
        catch (Exception ex)
        {
            return new ProcessResult(-1, string.Empty, ex.Message, false);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(90);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(effectiveTimeout);

        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            timedOut = !cancellationToken.IsCancellationRequested;
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch
            {
                // The process exited between the check and the kill; nothing to do.
            }
        }

        string stdout = string.Empty, stderr = string.Empty;
        try
        {
            stdout = await stdoutTask.ConfigureAwait(false);
            stderr = await stderrTask.ConfigureAwait(false);
        }
        catch
        {
            // Streams may be torn down when the process is killed.
        }

        return new ProcessResult(timedOut ? -1 : process.ExitCode, stdout, stderr, timedOut);
    }

    public Task<ProcessResult> PowerShellAsync(string script, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var shell = OperatingSystem.IsWindows() ? "powershell.exe" : "pwsh";
        return RunAsync(shell, new[]
        {
            "-NoProfile",
            "-NonInteractive",
            "-ExecutionPolicy", "Bypass",
            "-Command", script,
        }, timeout, cancellationToken);
    }
}
