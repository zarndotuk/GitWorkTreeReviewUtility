using WorktreeReviewTool.Helpers;
using WorktreeReviewTool.Models;
using WorktreeReviewTool.Utilities;

namespace WorktreeReviewTool.Services;

public sealed class WorktreeService
{
    private readonly GitService _git;
    private readonly WorktreeStatusService _statusService;
    private readonly AppLogger _logger;
    private readonly DryRunContext _dryRun;

    public WorktreeService(GitService git, WorktreeStatusService statusService, AppLogger logger, DryRunContext dryRun)
    {
        _git = git;
        _statusService = statusService;
        _logger = logger;
        _dryRun = dryRun;
    }

    public void Create(RepoConfig repo, WorktreePlan plan)
    {
        _logger.Info($"Fetching '{repo.MainBranch}' and '{plan.RemoteSourceBranch}' from origin...");
        _git.FetchRemoteBranch(repo.Path, repo.MainBranch);
        _git.FetchRemoteBranch(repo.Path, plan.RemoteSourceBranch);

        if (_dryRun.IsEnabled)
            _logger.Command($"[DRY RUN] create directory {plan.WorktreeRoot}");
        else
            Directory.CreateDirectory(plan.WorktreeRoot);

        _git.AddWorktree(
            repoPath: repo.Path,
            worktreePath: plan.WorktreePath,
            reviewBranchName: plan.ReviewBranchName,
            sourceRef: plan.SourceRef);

        _logger.Success(_dryRun.IsEnabled
            ? "Dry run complete. No worktree was created."
            : $"Worktree created: {plan.WorktreePath}");
    }

    public List<WorktreeDisplayItem> List(RepoConfig repo)
    {
        var worktrees = _git.GetWorktrees(repo.Path)
            .Skip(1)
            .Where(worktree => !PathHelper.SamePath(worktree.Path, repo.Path));

        return _statusService.BuildDisplayItems(worktrees);
    }

    public WorktreeDisplayItem GetStatus(GitWorktree worktree) => _statusService.GetStatus(worktree);

    public void Remove(string repoPath, GitWorktree worktree)
    {
        RemoveWorktreeWithFallback(repoPath, worktree.Path);
        DeleteReviewBranchIfSafe(repoPath, worktree.Branch);
    }

    public void Prune(string repoPath) => _git.PruneWorktrees(repoPath);

    private void DeleteReviewBranchIfSafe(string repoPath, string branchName)
    {
        if (string.IsNullOrWhiteSpace(branchName))
        {
            _logger.Warning("Skipped branch delete because no branch was detected.");
            return;
        }

        if (!branchName.StartsWith("review/", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Warning($"Skipped branch delete because '{branchName}' is not a review/* branch.");
            return;
        }

        _git.DeleteLocalBranch(repoPath, branchName);
        _logger.Success(_dryRun.IsEnabled
            ? $"Review branch delete planned: {branchName}"
            : $"Deleted local review branch: {branchName}");
    }

    private void RemoveWorktreeWithFallback(string repoPath, string worktreePath)
    {
        try
        {
            _git.RemoveWorktree(repoPath, worktreePath);
        }
        catch (GitCommandException)
        {
            _logger.Warning("git worktree remove failed. Attempting fallback cleanup...");
            _git.PruneWorktrees(repoPath);

            if (!_dryRun.IsEnabled && Directory.Exists(worktreePath))
            {
                Directory.Delete(worktreePath, true);
                _logger.Success($"Deleted leftover directory: {worktreePath}");
            }
        }
    }
}
