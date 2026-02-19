using Microsoft.Extensions.DependencyInjection;
using ClaudeGui.ViewModels;

namespace ClaudeGui.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddClaudeGuiServices(this IServiceCollection services)
    {
        // Services
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IClaudeProcessService, ClaudeProcessService>();
        services.AddSingleton<IGitService, GitService>();
        services.AddSingleton<IWorkspaceService, WorkspaceService>();

        // ViewModels
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<ChatViewModel>();
        services.AddTransient<SessionListViewModel>();
        services.AddTransient<WorkspaceListViewModel>();
        services.AddTransient<SettingsViewModel>();

        return services;
    }
}
