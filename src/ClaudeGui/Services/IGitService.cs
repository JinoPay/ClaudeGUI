using System.Collections.Generic;
using System.Threading.Tasks;

namespace ClaudeGui.Services;

public interface IGitService
{
    Task<bool> IsGitRepoAsync(string path);
    Task<List<string>> GetBranchesAsync(string repoPath);
    Task<string?> GetCurrentBranchAsync(string repoPath);
    Task<bool> AddWorktreeAsync(string repoPath, string worktreePath, string branchName);
    Task<bool> RemoveWorktreeAsync(string repoPath, string worktreePath);
}
