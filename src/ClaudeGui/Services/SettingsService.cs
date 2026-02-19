using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public class SettingsService : ISettingsService
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ClaudeGui");

    private static readonly string SettingsFilePath = Path.Combine(SettingsDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public AppSettings Current { get; private set; } = new();

    public async Task LoadAsync()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = await File.ReadAllTextAsync(SettingsFilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings != null)
                {
                    Current = settings;
                    return;
                }
            }
        }
        catch
        {
            // Fall through to defaults
        }

        Current = new AppSettings();
        await SaveAsync();
    }

    public async Task SaveAsync()
    {
        Directory.CreateDirectory(SettingsDirectory);
        var json = JsonSerializer.Serialize(Current, JsonOptions);
        await File.WriteAllTextAsync(SettingsFilePath, json);
    }

    public async Task AddRecentDirectoryAsync(string path)
    {
        Current.RecentDirectories.Remove(path);
        Current.RecentDirectories.Insert(0, path);
        if (Current.RecentDirectories.Count > 10)
            Current.RecentDirectories.RemoveRange(10, Current.RecentDirectories.Count - 10);
        await SaveAsync();
    }
}
