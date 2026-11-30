using WorktreeReviewTool.Helpers;
using WorktreeReviewTool.Models;

namespace WorktreeReviewTool.Planning;

public static class WorktreePlanner
{
    private const int ShortWorktreeNameLength = 6;

    public static WorktreePlan CreatePlan(RepoConfig repo, string sourceBranch)
    {
        var remoteSourceBranch = BranchNameHelper.GetRemoteBranchName(sourceBranch);
        var sourceRef = $"origin/{remoteSourceBranch}";
        var shortName = BranchNameHelper.MakeShortName(sourceBranch, ShortWorktreeNameLength);
        var worktreeRoot = WorktreePathHelper.GetWorktreeRoot(repo);
        var repoFolderName = WorktreePathHelper.MakeSafeFolderName(new DirectoryInfo(repo.Path).Name);
        var folderName = $"{repoFolderName}-review-{shortName}";
        var worktreePath = WorktreePathHelper.GetAvailableWorktreePath(worktreeRoot, folderName);
        var reviewBranchName = BranchNameHelper.MakeReviewBranchName(Path.GetFileName(worktreePath));

        return new WorktreePlan(
            RepoName: repo.Name,
            RepoPath: repo.Path,
            MainBranch: repo.MainBranch,
            SourceRef: sourceRef,
            RemoteSourceBranch: remoteSourceBranch,
            ReviewBranchName: reviewBranchName,
            WorktreeRoot: worktreeRoot,
            WorktreePath: worktreePath);
    }

    public static WorktreePlan CreatePlan(RepoConfig repo, string sourceBranch, string worktreePath)
    {
        var fullPath = Path.GetFullPath(worktreePath.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var worktreeRoot = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException($"Location must include a parent folder: {fullPath}");

        return CreatePlan(repo, sourceBranch) with
        {
            WorktreeRoot = worktreeRoot,
            WorktreePath = fullPath,
            ReviewBranchName = BranchNameHelper.MakeReviewBranchName(Path.GetFileName(fullPath))
        };
    }
}
