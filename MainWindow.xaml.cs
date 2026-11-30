using System.Collections.ObjectModel;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.Graphics;
using WorktreeReviewTool.Helpers;
using WorktreeReviewTool.Models;
using WorktreeReviewTool.Planning;
using WorktreeReviewTool.Services;
using WorktreeReviewTool.Utilities;
using WorktreeReviewTool.Validation;

namespace WorktreeReviewTool;

public sealed partial class MainWindow : Window
{
    private const string AppTitle = "Git Worktree Review";
    private const string ConfigFileName = "repos.json";
    private const int MaxChangedFilesShown = 10;

    private readonly AppLogger _logger = new();
    private readonly DryRunContext _dryRun = new();
    private readonly GitService _git;
    private readonly WorktreeService _worktrees;
    private readonly ReviewToolLauncher _launcher;
    private readonly RepositoryValidator _validator;
    private DevinLauncher _devin;
    private readonly ObservableCollection<RepoConfig> _repositories = [];
    private readonly ObservableCollection<WorktreeRow> _rows = [];
    private readonly StringBuilder _log = new();
    private int _busyCount;
    private bool _locationEdited;
    private bool _settingLocation;

    public MainWindow()
    {
        InitializeComponent();
        Title = AppTitle;
        AppWindow.Resize(new SizeInt32(1200, 900));

        _git = new GitService(_logger, _dryRun);
        _worktrees = new WorktreeService(_git, new WorktreeStatusService(_git), _logger, _dryRun);
        _launcher = new ReviewToolLauncher(_logger, _dryRun);
        _validator = new RepositoryValidator(_git);
        _devin = new DevinLauncher(new DevinConfig(), _logger, _dryRun);
        _logger.Logged += OnLogged;

        RepoComboBox.ItemsSource = _repositories;
        WorktreeListView.ItemsSource = _rows;
        UpdateControlState();
    }

    private RepoConfig? SelectedRepo => RepoComboBox.SelectedItem as RepoConfig;

    private bool IsBusy => _busyCount > 0;

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        RootGrid.Loaded -= RootGrid_Loaded;
        var configPath = Path.Combine(AppContext.BaseDirectory, ConfigFileName);

        await RunBusyAsync(async () =>
        {
            var configResult = ConfigService.LoadOrCreate(configPath);
            _devin = new DevinLauncher(configResult.Config.Devin ?? new DevinConfig(), _logger, _dryRun);
            if (configResult.WasCreated)
            {
                ShowStatus(InfoBarSeverity.Informational, "Config created",
                    $"A sample repos.json was created at {configPath}. Edit it with your repositories, or use Browse... to pick one now.");
                return;
            }

            var results = await Task.Run(() => _validator.ValidateAll(configResult.Config.Repositories));
            LogValidation(results);

            foreach (var result in results.Where(result => result.IsSelectable))
                _repositories.Add(result.Repo);

            var skipped = results.Count(result => !result.IsSelectable);
            if (skipped > 0)
                ShowStatus(InfoBarSeverity.Warning, "Some repositories were skipped",
                    $"{skipped} repository entries in repos.json failed validation. See Output for details.");
            else if (_repositories.Count == 0)
                ShowStatus(InfoBarSeverity.Informational, "No repositories",
                    "repos.json has no repositories. Use Browse... to pick one.");
        }, "Could not load repos.json");

        if (_repositories.Count > 0)
            RepoComboBox.SelectedIndex = 0;
    }

    private async void RepoComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _locationEdited = false;
        UpdateLocationSuggestion();
        await RefreshWorktreesAsync();
    }

    private async void BrowseRepoButton_Click(object sender, RoutedEventArgs e)
    {
        var folder = await PickFolderAsync();
        if (folder is null)
            return;

        var template = _repositories.FirstOrDefault();
        RepoConfig? repo = null;

        await RunBusyAsync(async () =>
        {
            var candidate = await Task.Run(() => CreateBrowsedRepo(folder, template));
            var existing = _repositories.FirstOrDefault(r => PathHelper.SamePath(r.Path, candidate.Path));
            if (existing is not null)
            {
                repo = existing;
                return;
            }

            var result = await Task.Run(() => _validator.Validate(candidate));
            LogValidation([result]);

            if (!result.IsSelectable)
            {
                ShowStatus(InfoBarSeverity.Error, "Not a usable repository", string.Join(Environment.NewLine, result.Errors));
                return;
            }

            _repositories.Add(candidate);
            repo = candidate;
        }, "Could not open repository");

        if (repo is not null)
            RepoComboBox.SelectedItem = repo;
    }

    private void DryRunToggle_Toggled(object sender, RoutedEventArgs e)
    {
        _dryRun.IsEnabled = DryRunToggle.IsOn;
        Title = _dryRun.IsEnabled ? $"{AppTitle} [DRY RUN]" : AppTitle;
        _logger.Info(_dryRun.IsEnabled ? "Dry-run mode enabled." : "Dry-run mode disabled.");
    }

    private void BranchTextBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateLocationSuggestion();

    private void LocationTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_settingLocation)
            _locationEdited = !string.IsNullOrWhiteSpace(LocationTextBox.Text);

        UpdatePlanPreview();
    }

    private async void BrowseLocationButton_Click(object sender, RoutedEventArgs e)
    {
        var parentFolder = await PickFolderAsync();
        if (parentFolder is null)
            return;

        var folderName = Path.GetFileName(LocationTextBox.Text.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(folderName))
            folderName = TryCreateDefaultPlan() is { } plan ? Path.GetFileName(plan.WorktreePath) : "review";

        SetLocation(Path.Combine(parentFolder, folderName));
        _locationEdited = true;
        UpdatePlanPreview();
    }

    private async void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        var plan = TryCreatePlan(out var error);
        if (plan is null || SelectedRepo is not { } repo)
        {
            ShowStatus(InfoBarSeverity.Warning, "Cannot create worktree", error ?? "Select a repository first.");
            return;
        }

        var created = false;
        await RunBusyAsync(async () =>
        {
            await Task.Run(() => _worktrees.Create(repo, plan));
            created = true;
        }, "Failed to create worktree");

        if (!created)
            return;

        if (_dryRun.IsEnabled)
            ShowStatus(InfoBarSeverity.Success, "Dry run complete", $"No changes were made. Would create {plan.WorktreePath}");
        else
            ShowStatus(InfoBarSeverity.Success, "Worktree created", $"{plan.WorktreePath} on {plan.ReviewBranchName}");

        if (OpenAfterCreateCheckBox.IsChecked == true)
            _launcher.Start(repo, plan.WorktreePath);

        if (ReviewAfterCreateCheckBox.IsChecked == true)
            StartDevinReview(new DevinReviewRequest(repo.Name, plan.WorktreePath, plan.ReviewBranchName, plan.SourceRef, $"origin/{repo.MainBranch}"));

        _locationEdited = false;
        BranchTextBox.Text = "";
        SetLocation("");
        await RefreshWorktreesAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshWorktreesAsync();

    private void WorktreeListView_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateControlState();

    private void OpenWorktreeButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is WorktreeRow row && SelectedRepo is { } repo)
            _launcher.Start(repo, row.Path);
    }

    private async void ReviewWorktreeButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not WorktreeRow row || SelectedRepo is not { } repo)
            return;

        string? upstream = null;
        await RunBusyAsync(async () => upstream = await Task.Run(() => _git.GetUpstream(row.Path)), "Could not read the worktree's upstream branch");
        StartDevinReview(new DevinReviewRequest(repo.Name, row.Path, row.Branch, upstream ?? "an unknown upstream branch", $"origin/{repo.MainBranch}"));
    }

    private void StartDevinReview(DevinReviewRequest request)
    {
        try
        {
            _devin.StartReview(request);
        }
        catch (Exception ex)
        {
            _logger.Error(ex.Message);
            ShowStatus(InfoBarSeverity.Error, "Could not start Devin review", ex.Message);
        }
    }

    private async void RemoveWorktreeButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is WorktreeRow row)
            await RemoveWorktreesAsync([row]);
    }

    private async void RemoveSelectedButton_Click(object sender, RoutedEventArgs e) =>
        await RemoveWorktreesAsync(WorktreeListView.SelectedItems.OfType<WorktreeRow>().ToList());

    private async void RemoveAllButton_Click(object sender, RoutedEventArgs e) =>
        await RemoveWorktreesAsync(_rows.ToList());

    private async Task RefreshWorktreesAsync()
    {
        _rows.Clear();

        if (SelectedRepo is { } repo)
        {
            await RunBusyAsync(async () =>
            {
                var items = await Task.Run(() => _worktrees.List(repo));
                foreach (var item in items)
                    _rows.Add(new WorktreeRow(item));
            }, "Could not list worktrees");
        }

        EmptyListText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        WorktreesHeaderText.Text = _rows.Count == 0 ? "Existing worktrees" : $"Existing worktrees ({_rows.Count})";
        UpdateControlState();
    }

    private async Task RemoveWorktreesAsync(IReadOnlyList<WorktreeRow> rows)
    {
        if (rows.Count == 0 || SelectedRepo is not { } repo)
            return;

        List<WorktreeDisplayItem> items = [];
        await RunBusyAsync(async () =>
            items = await Task.Run(() => rows.Select(row => _worktrees.GetStatus(row.Item.Worktree)).ToList()),
            "Could not check worktree status");

        if (items.Count == 0 || !await ConfirmRemovalAsync(items))
            return;

        var failures = new List<string>();
        await RunBusyAsync(() => Task.Run(() =>
        {
            foreach (var item in items)
            {
                try
                {
                    _worktrees.Remove(repo.Path, item.Worktree);
                }
                catch (Exception ex)
                {
                    _logger.Error(ex.Message);
                    failures.Add(Path.GetFullPath(item.Worktree.Path));
                }
            }

            try
            {
                _worktrees.Prune(repo.Path);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex.Message);
            }
        }), "Worktree cleanup failed");

        if (failures.Count > 0)
            ShowStatus(InfoBarSeverity.Error, $"Failed to remove {failures.Count} of {items.Count} worktree(s)",
                $"{string.Join(Environment.NewLine, failures)}{Environment.NewLine}Close editors or terminals using these folders and try again. See Output for details.");
        else if (_dryRun.IsEnabled)
            ShowStatus(InfoBarSeverity.Success, "Dry run complete", $"No changes were made. {items.Count} worktree(s) would be removed.");
        else
            ShowStatus(InfoBarSeverity.Success, "Worktrees removed", $"Removed {items.Count} worktree(s).");

        await RefreshWorktreesAsync();
    }

    private async Task<bool> ConfirmRemovalAsync(IReadOnlyList<WorktreeDisplayItem> items)
    {
        var dirty = items.Where(item => item.HasChanges).ToList();
        var panel = new StackPanel { Spacing = 12 };

        panel.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = "These worktrees will be force-removed. Local branches starting with review/ are deleted; other branches are kept."
        });
        panel.Children.Add(CreateMonospaceBlock(string.Join(Environment.NewLine,
            items.Select(item => $"{Path.GetFullPath(item.Worktree.Path)}  [{(string.IsNullOrWhiteSpace(item.Worktree.Branch) ? "detached" : item.Worktree.Branch)}]"))));

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = items.Count == 1 ? "Remove worktree?" : $"Remove {items.Count} worktrees?",
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            Content = panel
        };

        if (dirty.Count > 0)
        {
            panel.Children.Add(new InfoBar
            {
                IsOpen = true,
                IsClosable = false,
                Severity = InfoBarSeverity.Warning,
                Title = "Uncommitted changes",
                Message = $"{dirty.Count} worktree(s) have uncommitted changes that will be lost."
            });
            panel.Children.Add(CreateMonospaceBlock(FormatChangedFiles(dirty)));

            var discardCheckBox = new CheckBox { Content = "Discard these uncommitted changes" };
            discardCheckBox.Checked += (_, _) => dialog.IsPrimaryButtonEnabled = true;
            discardCheckBox.Unchecked += (_, _) => dialog.IsPrimaryButtonEnabled = false;
            dialog.IsPrimaryButtonEnabled = false;
            panel.Children.Add(discardCheckBox);
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task RunBusyAsync(Func<Task> action, string failureTitle)
    {
        _busyCount++;
        UpdateControlState();

        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.Error(ex.Message);
            ShowStatus(InfoBarSeverity.Error, failureTitle, $"{ex.Message.Split(Environment.NewLine)[0]} See Output for details.");
        }
        finally
        {
            _busyCount--;
            UpdateControlState();
        }
    }

    private void UpdateControlState()
    {
        var idle = !IsBusy;
        BusyBar.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;

        foreach (var control in new Control[] { RepoComboBox, BrowseRepoButton, BranchTextBox, LocationTextBox, BrowseLocationButton, RefreshButton, DryRunToggle, WorktreeListView })
            control.IsEnabled = idle;

        CreateButton.IsEnabled = idle && SelectedRepo is not null;
        RemoveSelectedButton.IsEnabled = idle && WorktreeListView.SelectedItems.Count > 0;
        RemoveAllButton.IsEnabled = idle && _rows.Count > 0;
    }

    private void UpdateLocationSuggestion()
    {
        if (!_locationEdited)
            SetLocation(TryCreateDefaultPlan()?.WorktreePath ?? "");

        UpdatePlanPreview();
    }

    private void UpdatePlanPreview()
    {
        var plan = TryCreatePlan(out _);
        PlanPreviewText.Text = plan is null ? "" : $"Creates {plan.ReviewBranchName} from {plan.SourceRef}";
    }

    private void SetLocation(string location)
    {
        _settingLocation = true;
        LocationTextBox.Text = location;
        _settingLocation = false;
    }

    private WorktreePlan? TryCreateDefaultPlan()
    {
        var branch = BranchTextBox.Text.Trim();
        if (SelectedRepo is not { } repo || branch.Length == 0)
            return null;

        try
        {
            return WorktreePlanner.CreatePlan(repo, branch);
        }
        catch
        {
            return null;
        }
    }

    private WorktreePlan? TryCreatePlan(out string? error)
    {
        var branch = BranchTextBox.Text.Trim();
        var location = LocationTextBox.Text.Trim();
        error = null;

        if (SelectedRepo is not { } repo)
            error = "Select a repository first.";
        else if (branch.Length == 0)
            error = "Enter the branch to review.";
        else if (location.Length == 0)
            error = "Choose a worktree location.";
        else if (!Path.IsPathFullyQualified(location))
            error = @"Worktree location must be a full path, for example C:\Develop\my-repo-review.";

        if (error is not null)
            return null;

        try
        {
            var plan = WorktreePlanner.CreatePlan(SelectedRepo!, branch, location);
            if (Directory.Exists(plan.WorktreePath) && Directory.EnumerateFileSystemEntries(plan.WorktreePath).Any())
            {
                error = $"Folder already exists and is not empty: {plan.WorktreePath}";
                return null;
            }

            return plan;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private RepoConfig CreateBrowsedRepo(string folder, RepoConfig? template)
    {
        var repoPath = _git.GetTopLevel(folder) ?? folder;

        return new RepoConfig
        {
            Name = new DirectoryInfo(repoPath).Name,
            Path = repoPath,
            MainBranch = _git.GetDefaultBranch(repoPath),
            WorktreeRoot = Directory.GetParent(repoPath)?.FullName,
            ReviewCommand = template?.ReviewCommand ?? "cmd.exe",
            ReviewArguments = template is null ? ["/c", "code.cmd", "-n", "."] : [.. template.ReviewArguments]
        };
    }

    private async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker(AppWindow.Id);
        var result = await picker.PickSingleFolderAsync();
        return result?.Path;
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Title = title;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }

    private void LogValidation(IEnumerable<RepoValidationResult> results)
    {
        foreach (var result in results)
        {
            var name = string.IsNullOrWhiteSpace(result.Repo.Name) ? "(missing name)" : result.Repo.Name;
            if (result.Errors.Count == 0 && result.Warnings.Count == 0)
            {
                _logger.Success($"Validated {name}: OK");
                continue;
            }

            foreach (var warning in result.Warnings)
                _logger.Warning($"{name}: {warning}");

            foreach (var error in result.Errors)
                _logger.Error($"{name}: {error}");
        }
    }

    private void OnLogged(LogLevel level, string message)
    {
        var prefix = level switch
        {
            LogLevel.Warning => "WARN  ",
            LogLevel.Error => "ERROR ",
            _ => ""
        };
        var text = $"[{DateTime.Now:HH:mm:ss}] {prefix}{message}{Environment.NewLine}";

        if (DispatcherQueue.HasThreadAccess)
            AppendLog(text);
        else
            DispatcherQueue.TryEnqueue(() => AppendLog(text));
    }

    private void AppendLog(string text)
    {
        _log.Append(text);
        LogTextBlock.Text = _log.ToString();
        LogScrollViewer.UpdateLayout();
        LogScrollViewer.ChangeView(null, LogScrollViewer.ScrollableHeight, null);
    }

    private static ScrollViewer CreateMonospaceBlock(string text) => new()
    {
        MaxHeight = 160,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollMode = ScrollMode.Auto,
        Content = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Consolas"),
            IsTextSelectionEnabled = true
        }
    };

    private static string FormatChangedFiles(IEnumerable<WorktreeDisplayItem> dirtyItems)
    {
        var builder = new StringBuilder();

        foreach (var item in dirtyItems)
        {
            builder.AppendLine(Path.GetFullPath(item.Worktree.Path));
            foreach (var changedFile in item.ChangedFiles.Take(MaxChangedFilesShown))
                builder.AppendLine($"  {changedFile}");

            if (item.ChangedFiles.Count > MaxChangedFilesShown)
                builder.AppendLine($"  ...and {item.ChangedFiles.Count - MaxChangedFilesShown} more");
        }

        return builder.ToString().TrimEnd();
    }
}
