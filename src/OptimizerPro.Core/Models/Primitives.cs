using System.Globalization;

namespace OptimizerPro.Core.Models;

/// <summary>
/// How risky an operation is. Everything the app can do carries this label and the UI
/// surfaces it, so nothing is ever applied silently.
/// </summary>
public enum RiskLevel
{
    /// <summary>No effect on system functionality. Data is regenerable or genuinely disposable.</summary>
    Safe = 0,

    /// <summary>Reversible via the change journal, but changes behaviour. Requires a confirmation.</summary>
    Caution = 1,

    /// <summary>Never allowed. Windows components, security, drivers, networking or update plumbing.</summary>
    Protected = 2,
}

public enum ChangeKind
{
    RegistryValue,
    ServiceStartupType,
    StartupApprovedState,
    ScheduledTaskState,
    AppxPackageRemoved,
    FilesDeleted,
    RestorePoint,
}

/// <summary>The outcome of a single operation, always with a human readable reason.</summary>
public sealed record OperationOutcome(bool Success, string Message, long? BytesFreed = null, int ItemsAffected = 0, string? Error = null)
{
    public static OperationOutcome Ok(string message, long? bytesFreed = null, int itemsAffected = 0) =>
        new(true, message, bytesFreed, itemsAffected);

    public static OperationOutcome Fail(string message, string? error = null) =>
        new(false, message, Error: error);

    public static readonly OperationOutcome Skipped = new(true, "Nothing to do.");
}

public static class ByteFormatter
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

    /// <summary>Formats a byte count using binary units, e.g. "1.4 GB".</summary>
    public static string Format(long bytes)
    {
        if (bytes < 0) bytes = 0;
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        string text = unit == 0
            ? value.ToString("0", CultureInfo.InvariantCulture)
            : value.ToString(value >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture);
        return $"{text} {Units[unit]}";
    }

    public static double ToMegabytes(long bytes) => Math.Round(bytes / 1024d / 1024d, 1);
}

public static class Percent
{
    public static double Of(long value, long total) => total <= 0 ? 0 : Math.Round(value * 100d / total, 1);
}
