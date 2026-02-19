using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class DebugLogViewModel : ViewModelBase
{
    private readonly IDiagnosticLogger _logger;

    [ObservableProperty]
    private ObservableCollection<string> _logEntries = new();

    [ObservableProperty]
    private int _jsonErrorCount;

    [ObservableProperty]
    private int _eventCount;

    public DebugLogViewModel(IDiagnosticLogger logger)
    {
        _logger = logger;

        // Load existing entries
        foreach (var entry in _logger.GetEntries())
            _logEntries.Add(FormatEntry(entry));

        UpdateCounts();

        _logger.EntryAdded += OnEntryAdded;
    }

    private void OnEntryAdded(DiagnosticEntry entry)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            LogEntries.Add(FormatEntry(entry));

            // Keep in sync with ring buffer limit
            while (LogEntries.Count > 1000)
                LogEntries.RemoveAt(0);

            UpdateCounts();
        });
    }

    private void UpdateCounts()
    {
        JsonErrorCount = _logger.JsonErrorCount;
        EventCount = _logger.EventCount;
    }

    private static string FormatEntry(DiagnosticEntry entry)
    {
        return $"[{entry.Timestamp:HH:mm:ss.fff}] [{entry.Category}] {entry.Message}";
    }

    [RelayCommand]
    private void ClearLog()
    {
        _logger.Clear();
        LogEntries.Clear();
        UpdateCounts();
    }
}
