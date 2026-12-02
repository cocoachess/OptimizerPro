using System.Diagnostics;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;
using OptimizerPro.Core.Storage;
using Microsoft.Win32;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Startup programs, handled exactly the way Task Manager handles them: the entry is never
/// deleted, only the documented StartupApproved state is written, so enabling it again always
/// works.
/// </summary>
public sealed class StartupService
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string RunOnceKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce";
    private const string WowRunKey = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    private readonly ChangeJournal _journal;

    public StartupService(ChangeJournal journal)
    {
        _journal = journal;
    }

    private sealed record Location(string RegistryPath, RegistryHive Hive, RegistryView View, StartupScope Scope, StartupSource Source, string ApprovedSubKey);

    private static IEnumerable<Location> Locations()
    {
        yield return new Location(RunKey, RegistryHive.CurrentUser, RegistryView.Registry64, StartupScope.CurrentUser, StartupSource.RegistryRun, "Run");
        yield return new Location(RunOnceKey, RegistryHive.CurrentUser, RegistryView.Registry64, StartupScope.CurrentUser, StartupSource.RegistryRunOnce, "RunOnce");
        yield return new Location(RunKey, RegistryHive.LocalMachine, RegistryView.Registry64, StartupScope.AllUsers, StartupSource.RegistryRun, "Run");
        yield return new Location(RunOnceKey, RegistryHive.LocalMachine, RegistryView.Registry64, StartupScope.AllUsers, StartupSource.RegistryRunOnce, "RunOnce");
        yield return new Location(WowRunKey, RegistryHive.LocalMachine, RegistryView.Registry64, StartupScope.AllUsers, StartupSource.RegistryRun, "Run32");
    }

    public Task<IReadOnlyList<StartupEntry>> ScanAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<StartupEntry>>(() =>
        {
            var entries = new List<StartupEntry>();
            if (!OperatingSystem.IsWindows()) return entries;

            foreach (var location in Locations())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(location.Hive, location.View);
                    using var key = baseKey.OpenSubKey(location.RegistryPath);
                    if (key == null) continue;

                    var approved = ReadApprovedValues(baseKey, location);

                    foreach (var valueName in key.GetValueNames())
                    {
                        if (string.IsNullOrWhiteSpace(valueName)) continue;
                        var command = key.GetValue(valueName)?.ToString() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(command)) continue;

                        var exePath = ResolveExecutable(command);
                        entries.Add(new StartupEntry
                        {
                            Id = $"{location.RegistryPath}|{location.Hive}|{valueName}",
                            Name = valueName,
                            Command = command,
                            Scope = location.Scope,
                            Source = location.Source,
                            Location = $"{(location.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM")}\\{location.RegistryPath}",
                            ExecutablePath = exePath,
                            Publisher = GetPublisher(exePath),
                            Enabled = !approved.TryGetValue(valueName, out var state) || state,
                            Risk = RiskLevel.Caution,
                            IsKnown = IsKnownSuggested(valueName, exePath, out var advice),
                            Advice = advice ?? DefaultAdvice(exePath),
                        });
                    }
                }
                catch
                {
                    // A single unreadable key must not stop the scan.
                }
            }

            entries.AddRange(ScanStartupFolders(cancellationToken));
            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return entries;
        }, cancellationToken);
    }

    private static Dictionary<string, bool> ReadApprovedValues(RegistryKey baseKey, Location location)
    {
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var approvedKey = baseKey.OpenSubKey($@"{ApprovedRoot}\{location.ApprovedSubKey}");
            if (approvedKey == null) return result;

            foreach (var name in approvedKey.GetValueNames())
            {
                if (approvedKey.GetValue(name) is byte[] data && data.Length > 0)
                {
                    // Even first byte = enabled, odd = disabled. This is the layout Task Manager writes.
                    result[name] = data[0] % 2 == 0;
                }
            }
        }
        catch
        {
            // Treat unknown states as enabled.
        }

        return result;
    }

    private static IEnumerable<StartupEntry> ScanStartupFolders(CancellationToken cancellationToken)
    {
        var folders = new[]
        {
            (Path.Combine(AppPaths.AppData, @"Microsoft\Windows\Start Menu\Programs\Startup"), StartupScope.CurrentUser, RegistryHive.CurrentUser),
            (Path.Combine(AppPaths.ProgramData, @"Microsoft\Windows\Start Menu\Programs\Startup"), StartupScope.AllUsers, RegistryHive.LocalMachine),
        };

        foreach (var (folder, scope, hive) in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(folder)) continue;

            Dictionary<string, bool> approved;
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                approved = ReadApprovedValues(baseKey, new Location(string.Empty, hive, RegistryView.Registry64, scope, StartupSource.StartupFolder, "StartupFolder"));
            }
            catch
            {
                approved = new Dictionary<string, bool>();
            }

            foreach (var file in Directory.EnumerateFiles(folder))
            {
                var name = Path.GetFileName(file);
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                yield return new StartupEntry
                {
                    Id = $"folder|{file}",
                    Name = Path.GetFileNameWithoutExtension(name),
                    Command = file,
                    Scope = scope,
                    Source = StartupSource.StartupFolder,
                    Location = folder,
                    ExecutablePath = file,
                    Publisher = GetPublisher(file),
                    Enabled = !approved.TryGetValue(name, out var state) || state,
                    Risk = RiskLevel.Caution,
                    IsKnown = IsKnownSuggested(name, file, out var advice),
                    Advice = advice ?? "A shortcut placed in the Startup folder. Disable it if you do not recognise it.",
                };
            }
        }
    }

    public async Task<OperationOutcome> SetEnabledAsync(StartupEntry entry, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Startup management is only available on Windows.");

        try
        {
            var hive = entry.Scope == StartupScope.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
            var subKey = entry.Source switch
            {
                StartupSource.RegistryRun => "Run",
                StartupSource.RegistryRunOnce => "RunOnce",
                _ => "StartupFolder",
            };

            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            var approvedPath = $@"{ApprovedRoot}\{subKey}";
            using var key = baseKey.CreateSubKey(approvedPath, writable: true);
            if (key == null) return OperationOutcome.Fail("The startup approval registry key could not be opened.");

            var valueName = entry.Source == StartupSource.StartupFolder ? Path.GetFileName(entry.Command) : entry.Name;
            var previous = key.GetValue(valueName) as byte[];

            var payload = new byte[12];
            if (enabled)
            {
                payload[0] = 0x02;
            }
            else
            {
                payload[0] = 0x03;
                var stamp = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc());
                Array.Copy(stamp, 0, payload, 4, 8);
            }

            key.SetValue(valueName, payload, RegistryValueKind.Binary);
            entry.Enabled = enabled;

            await _journal.RecordAsync(new ChangeRecord
            {
                Kind = ChangeKind.StartupApprovedState,
                Target = $"{approvedPath}|{valueName}",
                Description = $"{(enabled ? "Enabled" : "Disabled")} startup entry {entry.Name}",
                PreviousValue = previous == null ? null : Convert.ToBase64String(previous),
                AppliedValue = Convert.ToBase64String(payload),
                Undoable = true,
            }, cancellationToken).ConfigureAwait(false);

            return OperationOutcome.Ok($"{entry.Name} {(enabled ? "enabled" : "disabled")}.");
        }
        catch (Exception ex)
        {
            return OperationOutcome.Fail($"Could not change {entry.Name}.", ex.Message);
        }
    }

    private static string? ResolveExecutable(string command)
    {
        try
        {
            var text = command.Trim();
            string candidate;
            if (text.StartsWith('"'))
            {
                var end = text.IndexOf('"', 1);
                candidate = end > 1 ? text[1..end] : text.Trim('"');
            }
            else
            {
                var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                candidate = exe >= 0 ? text[..(exe + 4)] : text.Split(' ')[0];
            }

            candidate = Environment.ExpandEnvironmentVariables(candidate.Trim());
            if (File.Exists(candidate)) return candidate;

            var fileName = Path.GetFileName(candidate);
            var inSystem = Path.Combine(AppPaths.WindowsDir, "System32", fileName);
            return File.Exists(inSystem) ? inSystem : null;
        }
        catch
        {
            return null;
        }
    }

    private static string GetPublisher(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return string.Empty;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            var company = info.CompanyName?.Trim();
            if (!string.IsNullOrEmpty(company)) return company;
            return info.FileDescription?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsKnownSuggested(string name, string? path, out string? advice)
    {
        advice = null;
        var text = (name + " " + (path ?? string.Empty)).ToLowerInvariant();

        var suggestions = new (string Keyword, RiskLevel Risk, string Advice)[]
        {
            ("cortana", RiskLevel.Safe, "Cortana is retired. Nothing depends on it."),
            ("onedrive", RiskLevel.Caution, "Only disable if you do not use OneDrive to sync files."),
            ("teams", RiskLevel.Caution, "Teams also starts from its own setting; disable here if you do not need it at sign-in."),
            ("discord", RiskLevel.Safe, "Discord starts faster when launched manually; nothing else is affected."),
            ("spotify", RiskLevel.Safe, "Spotify opens when you launch it."),
            ("steam", RiskLevel.Safe, "Steam still updates and launches normally when you open it."),
            ("skype", RiskLevel.Safe, "Skype is no longer developed."),
            ("candycrush", RiskLevel.Safe, "A preinstalled advertisement-funded game."),
            ("mcafee", RiskLevel.Caution, "Antivirus must keep running. Keep it enabled unless you use another security product."),
            ("norton", RiskLevel.Caution, "Antivirus must keep running. Keep it enabled unless you use another security product."),
            ("securityhealth", RiskLevel.Protected, "Part of Windows Security. Leave it enabled."),
            ("defender", RiskLevel.Protected, "Part of Windows Security. Leave it enabled."),
            ("realtek", RiskLevel.Protected, "Audio driver control panel. Leave it enabled to keep audio devices working."),
            ("audio", RiskLevel.Protected, "Audio component. Leave it enabled."),
            ("nvidia", RiskLevel.Caution, "Only disable if you do not use the NVIDIA control features it provides."),
            ("update", RiskLevel.Protected, "An updater. Leave it enabled unless you know what it updates."),
        };

        foreach (var (keyword, risk, text2) in suggestions)
        {
            if (!text.Contains(keyword, StringComparison.Ordinal)) continue;
            advice = text2;
            return risk != RiskLevel.Caution;
        }

        return false;
    }

    private static string DefaultAdvice(string? path) =>
        string.IsNullOrWhiteSpace(path)
            ? "The program file could not be found; it may already be uninstalled."
            : "Not in our catalogue. Disabling only prevents it from starting automatically.";
}
