namespace WorktreeReviewTool.Models;

public sealed class AppConfig
{
    public List<RepoConfig> Repositories { get; set; } = [];
    public DevinConfig Devin { get; set; } = new();
}
