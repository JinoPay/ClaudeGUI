using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Models;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class SessionListViewModel : ViewModelBase
{
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private ObservableCollection<SessionItemViewModel> _sessions = new();

    [ObservableProperty]
    private SessionItemViewModel? _selectedSession;

    public event Action<ChatSession>? SessionSelected;

    public SessionListViewModel(ISessionService sessionService)
    {
        _sessionService = sessionService;
    }

    [RelayCommand]
    public async Task LoadSessions()
    {
        var all = await _sessionService.GetAllSessionsAsync();
        Sessions.Clear();
        foreach (var s in all)
            Sessions.Add(new SessionItemViewModel(s));
    }

    partial void OnSelectedSessionChanged(SessionItemViewModel? value)
    {
        if (value != null)
            SessionSelected?.Invoke(value.Session);
    }

    [RelayCommand]
    private async Task DeleteSession(SessionItemViewModel? item)
    {
        if (item == null) return;

        await _sessionService.DeleteSessionAsync(item.Session.Id);
        Sessions.Remove(item);

        if (SelectedSession == item)
            SelectedSession = null;
    }

    public void RefreshList()
    {
        _ = LoadSessions();
    }
}
