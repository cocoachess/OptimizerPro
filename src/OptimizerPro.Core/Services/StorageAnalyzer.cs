using System.Text.Json.Serialization;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Services;

/// <summary>
/// Reads real disk usage and finds large files. Maintenance uses the Windows-native
/// Optimize-Volume path (Retrim on SSDs, defragmentation on hard disks) instead of
/// hand-rolled disk manipulation.
/// </summary>
public sealed class StorageAnalyzer
{
    private sealed class DiskDto
    {
        [JsonPropertyName("MediaType")] public string? MediaType { get; set; }
        [JsonPropertyName("FriendlyName")] public string? FriendlyName { get; set; }
    }

    private readonly IProcessRunner _runner;

    public StorageAnalyzer(IProcessRunner runner)
    {
        _runner = runner;
    }

    public static IReadOnlyList<DriveOverview> GetDrives()
    {
        var list = new List<DriveOverview>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                // Whole volumes only: a nested mount point is part of the volume above it.
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                if (drive.RootDirectory.Parent != null) continue;
                list.Add(new DriveOverview
                {
                    Name = drive.Name.TrimEnd(Path.DirectorySeparatorChar),
                    Label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Local disk" : drive.VolumeLabel,
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace,
                });
            }
            catch
            {
                // Volume disappeared or is inaccessible.
            }
        }

        return list;
    }

    public static string DefaultScanRoot()
    {
        var system = Path.GetPathRoot(Environment.SystemDirectory);
        return string.IsNullOrEmpty(system) ? "/" : system;
    }

    /// <summary>
    /// Walks a folder tree, returning the size of each top-level folder plus a bounded list of
    /// the largest files. Symbolic links and junctions are skipped, never followed.
    /// </summary>
    public Task<StorageAnalysisResult> AnalyzeAsync(
        string root,
        long largeFileThresholdBytes,
        IProgress<ProgressUpdate>? progress,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var result = new StorageAnalysisResult { RootPath = root };
            if (!Directory.Exists(root))
            {
                result.Warnings.Add($"Folder not found: {root}");
                return result;
            }

            string[] directories;
            try
            {
                directories = Directory.GetDirectories(root);
            }
            catch (Exception ex)
            {
                result.Warnings.Add(ex.Message);
                return result;
            }

            var largeFiles = new List<LargeFile>();
            long total = 0;
            int files = 0;
            var gate = new object();

            Parallel.ForEach(
                directories,
                new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = cancellationToken },
                directory =>
                {
                    var name = Path.GetFileName(directory);
                    if (name.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase)) return;

                    var node = new StorageNode { Name = name, FullPath = directory, IsDirectory = true };
                    var (bytes, count, denied) = Measure(directory, node, largeFiles, largeFileThresholdBytes, null);
                    node.Bytes = bytes;
                    node.FileCount = count;
                    node.AccessDenied = denied;

                    lock (gate)
                    {
                        result.TopLevel.Add(node);
                        total += bytes;
                        files += count;
                        progress?.Report(new ProgressUpdate($"Analysing {name}…"));
                    }
                });

            cancellationToken.ThrowIfCancellationRequested();

            result.TotalExamined = total;
            result.FilesExamined = files;
            result.TopLevel.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));
            result.LargeFiles.AddRange(largeFiles.OrderByDescending(f => f.Bytes).Take(80));

            progress?.Report(new ProgressUpdate($"Analysed {ByteFormatter.Format(total)} across {files:N0} files."));
            return result;
        }, cancellationToken);
    }

    private static (long Bytes, int Files, bool Denied) Measure(
        string directory,
        StorageNode? node,
        List<LargeFile> largeFiles,
        long threshold,
        CancellationToken? _)
    {
        long bytes = 0;
        int files = 0;
        bool denied = false;

        IEnumerable<FileSystemInfo> entries;
        try
        {
            entries = new DirectoryInfo(directory).EnumerateFileSystemInfos("*", new EnumerationOptions
            {
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                RecurseSubdirectories = false,
            });
        }
        catch
        {
            return (0, 0, true);
        }

        var subdirectories = new List<string>();

        try
        {
            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo subdirectory)
                {
                    subdirectories.Add(subdirectory.FullName);
                    continue;
                }

                if (entry is not FileInfo file) continue;
                try
                {
                    bytes += file.Length;
                    files++;

                    if (file.Length >= threshold)
                    {
                        lock (largeFiles)
                        {
                            if (largeFiles.Count < 400)
                            {
                                largeFiles.Add(new LargeFile
                                {
                                    Path = file.FullName,
                                    Bytes = file.Length,
                                    LastWrite = file.LastWriteTime,
                                });
                            }
                        }
                    }
                }
                catch
                {
                    // File vanished mid-walk.
                }
            }
        }
        catch
        {
            denied = true;
        }

        foreach (var subdirectory in subdirectories)
        {
            var child = node == null ? null : new StorageNode { Name = Path.GetFileName(subdirectory), FullPath = subdirectory, IsDirectory = true };
            var (childBytes, childFiles, childDenied) = Measure(subdirectory, child, largeFiles, threshold, null);
            bytes += childBytes;
            files += childFiles;
            denied |= childDenied;

            if (node != null && child != null)
            {
                child.Bytes = childBytes;
                child.FileCount = childFiles;
                child.AccessDenied = childDenied;
                node.Children.Add(child);
            }
        }

        return (bytes, files, denied);
    }

    public async Task<DiskMediaInfo?> GetMediaInfoAsync(string driveLetter, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return null;

        var letter = driveLetter.TrimEnd(':', '\\', '/');
        var script = $"$p = Get-Partition -DriveLetter '{letter}' -ErrorAction Stop | Get-Disk | Get-PhysicalDisk; " +
                     "$p | Select-Object MediaType,FriendlyName | ConvertTo-Json -Compress";
        var run = await _runner.PowerShellAsync(script, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        if (!run.Success) return null;

        var disk = PsJson.ParseList<DiskDto>(run.StdOut).FirstOrDefault();
        if (disk == null) return null;

        var mediaType = disk.MediaType ?? "Unspecified";
        var isSsd = mediaType.Contains("SSD", StringComparison.OrdinalIgnoreCase);
        return new DiskMediaInfo(letter, $"{mediaType} · {disk.FriendlyName}", isSsd);
    }

    /// <summary>
    /// Runs the Windows Optimize-Volume tool, which selects Retrim for solid-state drives and
    /// defragmentation for hard disks. Nothing custom and nothing undocumented.
    /// </summary>
    public async Task<OperationOutcome> OptimizeVolumeAsync(string driveLetter, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return OperationOutcome.Fail("Volume optimisation is only available on Windows.");
        if (!Elevation.IsAdministrator) return OperationOutcome.Fail("Optimising a volume needs administrator rights.");

        var letter = driveLetter.TrimEnd(':', '\\', '/');
        var script = $"$ErrorActionPreference='Stop'; $r = Optimize-Volume -DriveLetter '{letter}' -Verbose 4>&1; $r | Out-String";
        var run = await _runner.PowerShellAsync(script, TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);

        if (!run.Success)
        {
            return OperationOutcome.Fail("Windows could not optimise this volume.", run.Combined);
        }

        var detail = run.StdOut.Trim();
        if (detail.Length > 300) detail = detail[^300..];
        return OperationOutcome.Ok($"Windows Optimize-Volume completed for {letter}: {detail}");
    }
}
