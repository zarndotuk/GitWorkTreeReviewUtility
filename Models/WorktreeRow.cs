namespace WorktreeReviewTool.Models;

public sealed class WorktreeRow
{
    public WorktreeRow(WorktreeDisplayItem item)
    {
        Item = item;
    }

    public WorktreeDisplayItem Item { get; }
    public string Path => System.IO.Path.GetFullPath(Item.Worktree.Path);
    public string Branch => string.IsNullOrWhiteSpace(Item.Worktree.Branch) ? "(detached)" : Item.Worktree.Branch;
    public string Status => Item.Status;
    public bool HasChanges => Item.HasChanges;
    public string LastModified => Item.LastModified?.ToString("yyyy-MM-dd HH:mm") ?? "-";
}
