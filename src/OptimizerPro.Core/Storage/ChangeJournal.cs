using System.Text.Json;
using OptimizerPro.Core.Infrastructure;
using OptimizerPro.Core.Models;

namespace OptimizerPro.Core.Storage;

/// <summary>
/// Local, append-only record of every change the application makes. Nothing here is
/// uploaded; the file simply lets the user reverse a change later.
/// </summary>
public sealed class ChangeJournal
{
    private const int MaxRecords = 4000;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<ChangeRecord> _records = new();
    private bool _loaded;

    public IReadOnlyList<ChangeRecord> Records
    {
        get
        {
            EnsureLoaded();
            return _records;
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(AppPaths.JournalFile)) return;
            var json = File.ReadAllText(AppPaths.JournalFile);
            var state = JsonSerializer.Deserialize<ChangeJournalState>(json, Json.Options);
            if (state?.Records != null)
            {
                _records.AddRange(state.Records);
                _records.Sort((a, b) => b.TimestampUtc.CompareTo(a.TimestampUtc));
            }
        }
        catch
        {
            // A damaged journal must not block the app.
        }
    }

    public async Task RecordAsync(ChangeRecord record, CancellationToken cancellationToken = default)
    {
        EnsureLoaded();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _records.Insert(0, record);
            if (_records.Count > MaxRecords)
            {
                _records.RemoveRange(MaxRecords, _records.Count - MaxRecords);
            }

            await PersistAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task MarkUndoneAsync(string recordId, CancellationToken cancellationToken = default)
    {
        EnsureLoaded();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var record = _records.FirstOrDefault(r => r.Id == recordId);
            if (record != null)
            {
                record.Undone = true;
                await PersistAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        EnsureLoaded();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _records.Clear();
            await PersistAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task PersistAsync()
    {
        AppPaths.EnsureCreated();
        var state = new ChangeJournalState { Records = _records };
        var temp = AppPaths.JournalFile + ".tmp";
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(state, Json.Options)).ConfigureAwait(false);
        File.Move(temp, AppPaths.JournalFile, overwrite: true);
    }
}
