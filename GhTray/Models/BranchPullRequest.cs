namespace GhTray.Models;

/// <summary>An open pull request seen as an edge in the branch tree: <see cref="HeadBranch"/> is stacked on <see cref="BaseBranch"/>.</summary>
public sealed record BranchPullRequest(
    string HeadBranch,
    string BaseBranch,
    int Number,
    string Title,
    string Url,
    string Author,
    bool IsDraft);
