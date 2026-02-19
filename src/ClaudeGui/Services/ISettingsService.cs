using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public interface ISettingsService
{
    AppSettings Current { get; }
    Task LoadAsync();
    Task SaveAsync();
    Task AddRecentDirectoryAsync(string path);
}
