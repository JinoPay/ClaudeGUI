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
        services.AddSingleton<IDiagnosticLogger, DiagnosticLogger>();

        // ViewModels
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<ChatViewModel>();
        services.AddTransient<WorkspaceListViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<DebugLogViewModel>();

        return services;
    }
}
