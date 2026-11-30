using WorktreeReviewTool.Helpers;
using WorktreeReviewTool.Models;
using WorktreeReviewTool.Parsing;
using WorktreeReviewTool.Utilities;

namespace WorktreeReviewTool.Services;

public sealed class GitService
{
    private readonly AppLogger _logger;
    private readonly DryRunContext _dryRun;

    public GitService(AppLogger logger, DryRunContext dryRun)
    {
        _logger = logger;
        _dryRun = dryRun;
    }

    public void FetchRemoteBranch(string repoPath, string branchName)
    {
        var refSpec = $"+refs/heads/{branchName}:refs/remotes/origin/{branchName}";
        Run(repoPath, "fetch", "--verbose", "--progress", "--prune", "origin", refSpec);
    }

    public void AddWorktree(string repoPath, string worktreePath, string reviewBranchName, string sourceRef)
    {
        Run(repoPath, "worktree", "add", "-b", reviewBranchName, worktreePath, sourceRef);
    }

    public void RemoveWorktree(string repoPath, string worktreePath)
    {
        Run(repoPath, "worktree", "remove", "--force", worktreePath);
    }

    public void DeleteLocalBranch(string repoPath, string branchName)
    {
        Run(repoPath, "branch", "-D", branchName);
    }

    public void PruneWorktrees(string repoPath)
    {
        Run(repoPath, "worktree", "prune");
    }

    public List<GitWorktree> GetWorktrees(string repoPath)
    {
        var output = Capture(repoPath, "worktree", "list", "--porcelain");
        return GitWorktreeParser.Parse(output);
    }

    public string GetStatusPorcelain(string worktreePath)
    {
        return Capture(worktreePath, "status", "--porcelain");
    }

    public bool IsGitRepository(string repoPath)
    {
        var result = ProcessRunner.Run("git", repoPath, "rev-parse", "--is-inside-work-tree");
        return result.ExitCode == 0 && result.StandardOutput.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    public string? GetTopLevel(string path)
    {
        var result = ProcessRunner.Run("git", path, "rev-parse", "--show-toplevel");
        var topLevel = result.StandardOutput.Trim();

        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(topLevel) ? Path.GetFullPath(topLevel) : null;
    }

    public string? GetUpstream(string worktreePath)
    {
        var result = ProcessRunner.Run("git", worktreePath, "rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{upstream}");
        var upstream = result.StandardOutput.Trim();

        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(upstream) ? upstream : null;
    }

    public string GetDefaultBranch(string repoPath, string fallback = "main")
    {
        var result = ProcessRunner.Run("git", repoPath, "symbolic-ref", "--short", "refs/remotes/origin/HEAD");
        var branch = result.StandardOutput.Trim();

        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(branch)
            ? BranchNameHelper.GetRemoteBranchName(branch)
            : fallback;
    }

    private void Run(string workingDirectory, params string[] arguments)
    {
        LogCommand(arguments);

        if (_dryRun.IsEnabled)
            return;

        var result = ProcessRunner.Run("git", workingDirectory, arguments);

        if (!string.IsNullOrWhiteSpace(result.StandardOutput))
            _logger.Info(result.StandardOutput.Trim());

        if (!string.IsNullOrWhiteSpace(result.StandardError))
            _logger.Info(result.StandardError.Trim());

        if (result.ExitCode != 0)
            throw new GitCommandException(workingDirectory, arguments, result.ExitCode, result.StandardError, result.StandardOutput);
    }

    private static string Capture(string workingDirectory, params string[] arguments)
    {
        var result = ProcessRunner.Run("git", workingDirectory, arguments);

        if (result.ExitCode != 0)
            throw new GitCommandException(workingDirectory, arguments, result.ExitCode, result.StandardError, result.StandardOutput);

        return result.StandardOutput;
    }

    private void LogCommand(IReadOnlyList<string> arguments)
    {
        var prefix = _dryRun.IsEnabled ? "[DRY RUN] " : "> ";
        _logger.Command($"{prefix}git {CommandDisplay.Format(arguments)}");
    }
}
