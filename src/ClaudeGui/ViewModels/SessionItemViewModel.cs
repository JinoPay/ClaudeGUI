using System;
using System.Linq;
using ClaudeGui.Models;

namespace ClaudeGui.ViewModels;

public class SessionItemViewModel : ViewModelBase
{
    public ChatSession Session { get; }

    public string Name => Session.Name;

    public string Preview
    {
        get
        {
            var lastMsg = Session.Messages.LastOrDefault();
            if (lastMsg == null) return "빈 대화";
            var text = lastMsg.Content;
            return text.Length > 80 ? text[..80] + "..." : text;
        }
    }

    public string TimeAgo => FormatRelativeTime(Session.UpdatedAt);

    public bool IsArchived => Session.IsArchived;
    public string ArchiveMenuText => Session.IsArchived ? "보관 해제" : "보관";
    public double DisplayOpacity => Session.IsArchived ? 0.5 : 1.0;

    public SessionItemViewModel(ChatSession session)
    {
        Session = session;
    }

    private static string FormatRelativeTime(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;

        if (diff.TotalMinutes < 1) return "방금 전";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}분 전";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}시간 전";
        if (diff.TotalDays < 30) return $"{(int)diff.TotalDays}일 전";
        return dt.ToString("yyyy-MM-dd");
    }
}
