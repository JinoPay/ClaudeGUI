using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace ClaudeGui.Services;

public interface IDiagnosticLogger
{
    void Log(string category, string message);
    void LogRawLine(string line);
    void LogJsonError(string line, JsonException ex);
    void LogEvent(string? type, string? subtype);
    IReadOnlyList<DiagnosticEntry> GetEntries();
    int JsonErrorCount { get; }
    int EventCount { get; }
    void Clear();
    event Action<DiagnosticEntry>? EntryAdded;
}

public record DiagnosticEntry(DateTime Timestamp, string Category, string Message);

public class DiagnosticLogger : IDiagnosticLogger
{
    private const int MaxEntries = 1000;
    private readonly ConcurrentQueue<DiagnosticEntry> _entries = new();
    private int _jsonErrorCount;
    private int _eventCount;

    public int JsonErrorCount => _jsonErrorCount;
    public int EventCount => _eventCount;

    public event Action<DiagnosticEntry>? EntryAdded;

    public void Log(string category, string message)
    {
        var entry = new DiagnosticEntry(DateTime.Now, category, message);
        Enqueue(entry);
    }

    public void LogRawLine(string line)
    {
        var truncated = line.Length > 200 ? line[..200] + "..." : line;
        var entry = new DiagnosticEntry(DateTime.Now, "RAW", truncated);
        Enqueue(entry);
    }

    public void LogJsonError(string line, JsonException ex)
    {
        System.Threading.Interlocked.Increment(ref _jsonErrorCount);
        var truncated = line.Length > 200 ? line[..200] + "..." : line;
        var entry = new DiagnosticEntry(DateTime.Now, "JSON_ERROR", $"{ex.Message} | Line: {truncated}");
        Enqueue(entry);
    }

    public void LogEvent(string? type, string? subtype)
    {
        System.Threading.Interlocked.Increment(ref _eventCount);
        var desc = subtype != null ? $"{type}/{subtype}" : type ?? "unknown";
        var entry = new DiagnosticEntry(DateTime.Now, "EVENT", desc);
        Enqueue(entry);
    }

    public IReadOnlyList<DiagnosticEntry> GetEntries()
    {
        return _entries.ToList();
    }

    public void Clear()
    {
        while (_entries.TryDequeue(out _)) { }
        System.Threading.Interlocked.Exchange(ref _jsonErrorCount, 0);
        System.Threading.Interlocked.Exchange(ref _eventCount, 0);
    }

    private void Enqueue(DiagnosticEntry entry)
    {
        _entries.Enqueue(entry);
        while (_entries.Count > MaxEntries)
            _entries.TryDequeue(out _);
        EntryAdded?.Invoke(entry);
    }
}
