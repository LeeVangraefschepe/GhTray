namespace GhTray.Models;

public sealed record BranchNode(string Name, BranchPullRequest? PullRequest, IReadOnlyList<BranchNode> Children);
