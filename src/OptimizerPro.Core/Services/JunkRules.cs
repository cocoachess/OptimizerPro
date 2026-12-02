using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>
/// The hand-written rules for disposable files. Nothing is generated dynamically and
/// nothing is "guessed": every rule below points at data Windows or an application
/// regenerates on demand. Each category states what it touches so the UI can be honest.
/// </summary>
public static class JunkRules
{
    public const string RecycleBinHandler = "recyclebin";

    public static IReadOnlyList<JunkCategory> Build()
    {
        var admin = OperatingSystem.IsWindows();
        var categories = new List<JunkCategory>
        {
            new()
            {
                Id = "user-temp",
                Name = "User temporary files",
                Description = "Scratch files left behind by installers, extractors and everyday applications.",
                WhatItTouches = "%TEMP% — files that are currently open by a running program are always skipped.",
                Risk = RiskLevel.Safe,
                Glyph = "temp",
                Rules = new[]
                {
                    new JunkRule { Root = "%TEMP%", MinimumAge = TimeSpan.FromHours(1) },
                },
            },
            new()
            {
                Id = "system-temp",
                Name = "System temporary files",
                Description = "The machine-wide temp folder used by setup programs and services.",
                WhatItTouches = "%SystemRoot%\\Temp",
                Risk = RiskLevel.Safe,
                RequiresAdmin = admin,
                Glyph = "temp",
                Rules = new[]
                {
                    new JunkRule { Root = "%SystemRoot%\\Temp", MinimumAge = TimeSpan.FromHours(1) },
                },
            },
            new()
            {
                Id = "windows-update-cache",
                Name = "Windows Update cache",
                Description = "Already-installed update packages that Windows keeps on disk after applying them.",
                WhatItTouches = "%SystemRoot%\\SoftwareDistribution\\Download — Windows re-downloads anything it still needs.",
                Risk = RiskLevel.Safe,
                RequiresAdmin = admin,
                Glyph = "update",
                Rules = new[]
                {
                    new JunkRule { Root = "%SystemRoot%\\SoftwareDistribution\\Download" },
                },
            },
            new()
            {
                Id = "delivery-optimization",
                Name = "Delivery Optimization cache",
                Description = "Peer-to-peer update fragments cached to share downloads across your local network.",
                WhatItTouches = "The Delivery Optimization cache for the Network Service account.",
                Risk = RiskLevel.Safe,
                RequiresAdmin = admin,
                Glyph = "update",
                Rules = new[]
                {
                    new JunkRule { Root = "%SystemRoot%\\ServiceProfiles\\NetworkService\\AppData\\Local\\Microsoft\\Windows\\DeliveryOptimization\\Cache" },
                },
            },
            new()
            {
                Id = "thumbnail-cache",
                Name = "Thumbnail and icon cache",
                Description = "Explorer's picture previews, which are rebuilt automatically when you next browse a folder.",
                WhatItTouches = "thumbcache_*.db and iconcache_*.db in your local Explorer folder.",
                Risk = RiskLevel.Safe,
                Glyph = "image",
                Rules = new[]
                {
                    new JunkRule
                    {
                        Root = "%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer",
                        TopLevelOnly = true,
                        Include = new[] { "thumbcache_*.db", "iconcache_*.db" },
                    },
                },
            },
            new()
            {
                Id = "crash-dumps",
                Name = "Crash dumps and memory dumps",
                Description = "Diagnostic dumps written when a program or Windows crashed in the past.",
                WhatItTouches = "CrashDumps, Minidump and LiveKernelReports folders.",
                Risk = RiskLevel.Safe,
                Glyph = "bug",
                Rules = new[]
                {
                    new JunkRule { Root = "%LOCALAPPDATA%\\CrashDumps" },
                    new JunkRule { Root = "%SystemRoot%\\Minidump" },
                    new JunkRule { Root = "%SystemRoot%\\LiveKernelReports" },
                },
            },
            new()
            {
                Id = "error-reporting",
                Name = "Error report queue",
                Description = "Queued Windows Error Reporting bundles waiting to be sent to Microsoft.",
                WhatItTouches = "WER ReportQueue, ReportArchive and Temp folders.",
                Risk = RiskLevel.Safe,
                RequiresAdmin = admin,
                Glyph = "bug",
                Rules = new[]
                {
                    new JunkRule { Root = "%ProgramData%\\Microsoft\\Windows\\WER\\ReportQueue" },
                    new JunkRule { Root = "%ProgramData%\\Microsoft\\Windows\\WER\\ReportArchive" },
                    new JunkRule { Root = "%ProgramData%\\Microsoft\\Windows\\WER\\Temp" },
                },
            },
            new()
            {
                Id = "windows-logs",
                Name = "Old Windows logs",
                Description = "Trace and setup logs from servicing operations that have already completed.",
                WhatItTouches = "%SystemRoot%\\Logs — only *.etl, *.log and *.cab trace files.",
                Risk = RiskLevel.Safe,
                RequiresAdmin = admin,
                Glyph = "log",
                Rules = new[]
                {
                    new JunkRule
                    {
                        Root = "%SystemRoot%\\Logs",
                        Include = new[] { "*.etl", "*.log", "*.cab" },
                        MinimumAge = TimeSpan.FromDays(2),
                    },
                    new JunkRule
                    {
                        Root = "%SystemRoot%\\Panther",
                        Include = new[] { "*.log", "*.etl" },
                        MinimumAge = TimeSpan.FromDays(2),
                    },
                },
            },
            new()
            {
                Id = "graphics-shader-cache",
                Name = "Graphics shader caches",
                Description = "Compiled shaders that games and desktop apps rebuild on their next launch.",
                WhatItTouches = "D3DSCache and vendor shader caches inside your local app data.",
                Risk = RiskLevel.Safe,
                Glyph = "image",
                Rules = new[]
                {
                    new JunkRule { Root = "%LOCALAPPDATA%\\D3DSCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\NVIDIA\\DXCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\NVIDIA\\GLCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\AMD\\DxCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\AMD\\DxcCache" },
                },
            },
            new()
            {
                Id = "browser-cache",
                Name = "Browser caches",
                Description = "Cached pages, images and compiled scripts from Chrome, Edge, Brave, Vivaldi, Opera and Firefox.",
                WhatItTouches = "Cache, Code Cache, GPUCache and ShaderCache folders only.",
                Risk = RiskLevel.Safe,
                Glyph = "globe",
                Warning = "Cookies, history, saved passwords, bookmarks, sessions and profiles are never touched. Open browsers may keep a few files locked; those are skipped.",
                Rules = new[]
                {
                    new JunkRule { Root = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\Code Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\GPUCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\ShaderCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\GrShaderCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\Code Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\GPUCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\ShaderCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\GrShaderCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\BraveSoftware\\Brave-Browser\\User Data\\*\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\BraveSoftware\\Brave-Browser\\User Data\\*\\Code Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\BraveSoftware\\Brave-Browser\\User Data\\*\\GPUCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Vivaldi\\User Data\\*\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Vivaldi\\User Data\\*\\Code Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Vivaldi\\User Data\\*\\GPUCache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Opera Software\\Opera GX Stable\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Opera Software\\Opera Stable\\Cache" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles\\*\\cache2" },
                    new JunkRule { Root = "%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles\\*\\startupCache" },
                },
            },
            new()
            {
                Id = "app-caches",
                Name = "Chat app caches",
                Description = "Cached media and scripts from Discord and Slack.",
                WhatItTouches = "Discord and Slack Cache / Code Cache / GPUCache folders.",
                Risk = RiskLevel.Safe,
                Glyph = "chat",
                Warning = "Message history, accounts and settings are stored elsewhere and are not affected.",
                Rules = new[]
                {
                    new JunkRule { Root = "%APPDATA%\\discord\\Cache" },
                    new JunkRule { Root = "%APPDATA%\\discord\\Code Cache" },
                    new JunkRule { Root = "%APPDATA%\\discord\\GPUCache" },
                    new JunkRule { Root = "%APPDATA%\\Slack\\Cache" },
                    new JunkRule { Root = "%APPDATA%\\Slack\\Code Cache" },
                    new JunkRule { Root = "%APPDATA%\\Slack\\GPUCache" },
                },
            },
            new()
            {
                Id = "recycle-bin",
                Name = "Recycle Bin",
                Description = "Files you deleted earlier that are still recoverable from the Recycle Bin.",
                WhatItTouches = "Every item in the Recycle Bin on all drives.",
                Risk = RiskLevel.Caution,
                Glyph = "trash",
                IncludedByDefault = true,
                Warning = "Emptying the Recycle Bin is permanent.",
                SpecialHandler = RecycleBinHandler,
                Rules = Array.Empty<JunkRule>(),
            },
        };

        return categories;
    }

    public static JunkCategory? Find(string id) => Build().FirstOrDefault(c => c.Id == id);
}
