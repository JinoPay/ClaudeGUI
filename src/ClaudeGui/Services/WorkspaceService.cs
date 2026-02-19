using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public class WorkspaceService : IWorkspaceService
{
    private static readonly string WorkspacesDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ClaudeGui", "workspaces");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IGitService _gitService;
    private readonly ISettingsService _settingsService;

    public event Action<Workspace>? WorkspaceSaved;

    public WorkspaceService(IGitService gitService, ISettingsService settingsService)
    {
        _gitService = gitService;
        _settingsService = settingsService;
        Directory.CreateDirectory(WorkspacesDirectory);
    }

    public async Task<List<Workspace>> GetAllWorkspacesAsync()
    {
        var workspaces = new List<Workspace>();

        if (!Directory.Exists(WorkspacesDirectory))
            return workspaces;

        foreach (var file in Directory.GetFiles(WorkspacesDirectory, "*.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var workspace = JsonSerializer.Deserialize<Workspace>(json, JsonOptions);
                if (workspace != null)
                    workspaces.Add(workspace);
            }
            catch
            {
                // Skip corrupted files
            }
        }

        return workspaces.OrderByDescending(w => w.UpdatedAt).ToList();
    }

    public async Task<Workspace> CreateWorkspaceAsync(string rootPath, string? name = null)
    {
        var existing = await FindWorkspaceByPathAsync(rootPath);
        if (existing != null)
            return existing;

        var isGit = await _gitService.IsGitRepoAsync(rootPath);
        string? branch = null;
        if (isGit)
            branch = await _gitService.GetCurrentBranchAsync(rootPath);

        var workspace = new Workspace
        {
            Name = name ?? Path.GetFileName(rootPath) ?? rootPath,
            RootPath = rootPath,
            IsGitRepo = isGit,
            GitBranch = branch,
            Type = WorkspaceType.Normal
        };

        await SaveWorkspaceAsync(workspace);
        return workspace;
    }

    public async Task<Workspace> CreateWorktreeAsync(string parentId, string branchName, string? targetPath = null)
    {
        var parent = await GetWorkspaceAsync(parentId)
            ?? throw new InvalidOperationException("부모 워크스페이스를 찾을 수 없습니다.");

        if (!parent.IsGitRepo)
            throw new InvalidOperationException("Git 저장소가 아닌 워크스페이스에는 워크트리를 추가할 수 없습니다.");

        string worktreePath;
        if (targetPath != null)
        {
            worktreePath = targetPath;
        }
        else
        {
            var repoName = Path.GetFileName(parent.RootPath);
            var folderName = $"{repoName}-{branchName}";
            var basePath = _settingsService.Current.WorktreeBasePath;
            if (!string.IsNullOrWhiteSpace(basePath))
            {
                Directory.CreateDirectory(basePath);
                worktreePath = Path.Combine(basePath, folderName);
            }
            else
            {
                worktreePath = Path.Combine(Path.GetDirectoryName(parent.RootPath)!, folderName);
            }
        }

        var success = await _gitService.AddWorktreeAsync(parent.RootPath, worktreePath, branchName);
        if (!success)
            throw new InvalidOperationException($"워크트리 생성에 실패했습니다: {branchName}");

        var workspace = new Workspace
        {
            Name = branchName,
            RootPath = worktreePath,
            ParentWorkspaceId = parentId,
            GitBranch = branchName,
            WorktreePath = worktreePath,
            Type = WorkspaceType.GitWorktree,
            IsGitRepo = true
        };

        await SaveWorkspaceAsync(workspace);
        return workspace;
    }

    public async Task DeleteWorkspaceAsync(string id, bool deleteFromDisk = false)
    {
        var workspace = await GetWorkspaceAsync(id);
        if (workspace == null) return;

        // Delete child worktrees first
        var all = await GetAllWorkspacesAsync();
        var children = all.Where(w => w.ParentWorkspaceId == id).ToList();
        foreach (var child in children)
        {
            await DeleteWorkspaceAsync(child.Id, deleteFromDisk);
        }

        // Remove git worktree from disk if requested
        if (deleteFromDisk && workspace.Type == WorkspaceType.GitWorktree && workspace.WorktreePath != null)
        {
            // Find parent to run git worktree remove
            var parent = workspace.ParentWorkspaceId != null
                ? await GetWorkspaceAsync(workspace.ParentWorkspaceId)
                : null;

            if (parent != null)
            {
                await _gitService.RemoveWorktreeAsync(parent.RootPath, workspace.WorktreePath);
            }
        }

        // Delete metadata file
        var filePath = GetWorkspaceFilePath(id);
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    public async Task<Workspace?> FindWorkspaceByPathAsync(string path)
    {
        var all = await GetAllWorkspacesAsync();
        var normalized = Path.GetFullPath(path);
        return all.FirstOrDefault(w =>
            string.Equals(Path.GetFullPath(w.RootPath), normalized, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<Workspace?> GetWorkspaceAsync(string id)
    {
        var filePath = GetWorkspaceFilePath(id);
        if (!File.Exists(filePath))
            return null;

        try
        {
            var json = await File.ReadAllTextAsync(filePath);
            return JsonSerializer.Deserialize<Workspace>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task SaveWorkspaceAsync(Workspace workspace)
    {
        workspace.UpdatedAt = DateTime.UtcNow;
        Directory.CreateDirectory(WorkspacesDirectory);
        var filePath = GetWorkspaceFilePath(workspace.Id);
        var json = JsonSerializer.Serialize(workspace, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);
        WorkspaceSaved?.Invoke(workspace);
    }

    private static string GetWorkspaceFilePath(string id)
    {
        return Path.Combine(WorkspacesDirectory, $"{id}.json");
    }
}
