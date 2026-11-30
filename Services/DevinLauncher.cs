using WorktreeReviewTool.Helpers;
using WorktreeReviewTool.Models;
using WorktreeReviewTool.Utilities;

namespace WorktreeReviewTool.Services;

public sealed record DevinReviewRequest(
    string RepoName,
    string WorktreePath,
    string ReviewBranch,
    string SourceRef,
    string BaseRef);

public sealed class DevinLauncher
{
    public const string DefaultReviewPrompt = """
        Use the review-mr skill to review the changes in this worktree.

        - Repository: {repoName}
        - Current branch: {reviewBranch}, created from {sourceRef}
        - Base branch: {baseRef}. Use it as the MR target and do not ask me to confirm it.
        - Diff: git diff {baseRef}...HEAD
        - Commits: git log {baseRef}..HEAD --oneline
        """;

    private static readonly string BundledDevinPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "Devin", "resources", "app", "extensions", "windsurf", "devin", "bin", "devin.exe");

    private static readonly string WindowsTerminalPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft", "WindowsApps", "wt.exe");

    private static readonly string PromptFolder = Path.Combine(Path.GetTempPath(), "GitWorktreeReview", "prompts");

    private readonly DevinConfig _config;
    private readonly AppLogger _logger;
    private readonly DryRunContext _dryRun;

    public DevinLauncher(DevinConfig config, AppLogger logger, DryRunContext dryRun)
    {
        _config = config;
        _logger = logger;
        _dryRun = dryRun;
    }

    public void StartReview(DevinReviewRequest request)
    {
        var devinPath = ResolveDevinPath()
            ?? throw new InvalidOperationException($"Devin CLI was not found at {BundledDevinPath}. Set Devin.Path in repos.json.");

        var promptFile = Path.Combine(PromptFolder, $"{WorktreePathHelper.MakeSafeFolderName(Path.GetFileName(request.WorktreePath))}.md");
        var devinArguments = new List<string>();
        if (!string.IsNullOrWhiteSpace(_config.PermissionMode))
            devinArguments.AddRange(["--permission-mode", _config.PermissionMode]);
        devinArguments.AddRange(["--prompt-file", promptFile]);

        var useWindowsTerminal = File.Exists(WindowsTerminalPath);
        string[] arguments = useWindowsTerminal
            ? ["new-tab", "--title", $"Review: {Path.GetFileName(request.WorktreePath)}", "-d", request.WorktreePath, devinPath, .. devinArguments]
            : ["/k", devinPath, .. devinArguments];
        var launcher = useWindowsTerminal ? "wt.exe" : "cmd.exe";

        if (_dryRun.IsEnabled)
        {
            _logger.Command($"[DRY RUN] {launcher} {CommandDisplay.Format(arguments)}");
            return;
        }

        Directory.CreateDirectory(PromptFolder);
        File.WriteAllText(promptFile, BuildPrompt(request));

        _logger.Command($"> {launcher} {CommandDisplay.Format(arguments)}");
        ProcessRunner.StartInNewConsole(launcher, request.WorktreePath, arguments);
        _logger.Success($"Started Devin review in {request.WorktreePath}");
    }

    private string BuildPrompt(DevinReviewRequest request)
    {
        var template = string.IsNullOrWhiteSpace(_config.ReviewPrompt) ? DefaultReviewPrompt : _config.ReviewPrompt;

        return template
            .Replace("{repoName}", request.RepoName)
            .Replace("{worktreePath}", request.WorktreePath)
            .Replace("{reviewBranch}", request.ReviewBranch)
            .Replace("{sourceRef}", request.SourceRef)
            .Replace("{baseRef}", request.BaseRef);
    }

    private string? ResolveDevinPath()
    {
        if (!string.IsNullOrWhiteSpace(_config.Path))
            return Environment.ExpandEnvironmentVariables(_config.Path);

        return File.Exists(BundledDevinPath) ? BundledDevinPath : null;
    }
}
