using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ClaudeGui.Services;

public class GitService : IGitService
{
    public async Task<bool> IsGitRepoAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return false;

        if (Directory.Exists(Path.Combine(path, ".git")) || File.Exists(Path.Combine(path, ".git")))
            return true;

        var (exitCode, _) = await RunGitAsync(path, "rev-parse --is-inside-work-tree");
        return exitCode == 0;
    }

    public async Task<List<string>> GetBranchesAsync(string repoPath)
    {
        var (exitCode, output) = await RunGitAsync(repoPath, "branch -a --format=%(refname:short)");
        if (exitCode != 0)
            return new List<string>();

        return output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .ToList();
    }

    public async Task<string?> GetCurrentBranchAsync(string repoPath)
    {
        var (exitCode, output) = await RunGitAsync(repoPath, "branch --show-current");
        if (exitCode != 0)
            return null;

        var branch = output.Trim();
        return string.IsNullOrEmpty(branch) ? null : branch;
    }

    public async Task<bool> AddWorktreeAsync(string repoPath, string worktreePath, string branchName)
    {
        var (exitCode, _) = await RunGitAsync(repoPath, $"worktree add \"{worktreePath}\" \"{branchName}\"");
        return exitCode == 0;
    }

    public async Task<bool> RemoveWorktreeAsync(string repoPath, string worktreePath)
    {
        var (exitCode, _) = await RunGitAsync(repoPath, $"worktree remove \"{worktreePath}\"");
        return exitCode == 0;
    }

    private static async Task<(int ExitCode, string Output)> RunGitAsync(string workingDirectory, string arguments)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                }
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, output);
        }
        catch
        {
            return (-1, string.Empty);
        }
    }
}
