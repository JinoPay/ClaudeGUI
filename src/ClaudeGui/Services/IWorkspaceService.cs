using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public interface IWorkspaceService
{
    event Action<Workspace>? WorkspaceSaved;
    Task<List<Workspace>> GetAllWorkspacesAsync();
    Task<Workspace> CreateWorkspaceAsync(string rootPath, string? name = null);
    Task<Workspace> CreateWorktreeAsync(string parentId, string branchName, string? targetPath = null);
    Task DeleteWorkspaceAsync(string id, bool deleteFromDisk = false);
    Task<Workspace?> FindWorkspaceByPathAsync(string path);
    Task<Workspace?> GetWorkspaceAsync(string id);
    Task SaveWorkspaceAsync(Workspace workspace);
}
