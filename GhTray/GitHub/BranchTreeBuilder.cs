using GhTray.Models;

namespace GhTray.GitHub;

/// <summary>Builds a branch tree from open pull requests, where each PR links its head branch under its base branch.</summary>
public static class BranchTreeBuilder
{
    public static BranchNode Build(string baseBranch, IReadOnlyList<BranchPullRequest> pullRequests)
    {
        var childrenByBase = LatestPerHead(pullRequests)
            .ToLookup(pullRequest => pullRequest.BaseBranch, StringComparer.Ordinal);

        return BuildNode(baseBranch, null, childrenByBase, new HashSet<string>(StringComparer.Ordinal));
    }

    /// <summary>Branches worth offering as a base: tree roots first (largest tree first), then every other branch alphabetically.</summary>
    public static IReadOnlyList<string> CandidateBases(IReadOnlyList<BranchPullRequest> pullRequests)
    {
        var latest = LatestPerHead(pullRequests).ToList();
        var heads = latest.Select(pullRequest => pullRequest.HeadBranch).ToHashSet(StringComparer.Ordinal);

        var roots = latest
            .Select(pullRequest => pullRequest.BaseBranch)
            .Where(name => !heads.Contains(name))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(root => CountDescendants(Build(root, latest)))
            .ThenBy(root => root, StringComparer.Ordinal);

        var inner = latest
            .Select(pullRequest => pullRequest.BaseBranch)
            .Where(heads.Contains)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal);

        return roots.Concat(inner).ToList();
    }

    public static int CountDescendants(BranchNode node) =>
        node.Children.Sum(child => 1 + CountDescendants(child));

    // A branch with several open PRs is placed once, under the base of its newest PR.
    private static IEnumerable<BranchPullRequest> LatestPerHead(IEnumerable<BranchPullRequest> pullRequests) =>
        pullRequests
            .GroupBy(pullRequest => pullRequest.HeadBranch, StringComparer.Ordinal)
            .Select(group => group.MaxBy(pullRequest => pullRequest.Number)!);

    private static BranchNode BuildNode(
        string name,
        BranchPullRequest? pullRequest,
        ILookup<string, BranchPullRequest> childrenByBase,
        HashSet<string> ancestors)
    {
        if (!ancestors.Add(name)) return new BranchNode(name, pullRequest, []); // Guard against base/head cycles.

        var children = childrenByBase[name]
            .OrderBy(child => child.HeadBranch, StringComparer.Ordinal)
            .Select(child => BuildNode(child.HeadBranch, child, childrenByBase, ancestors))
            .ToList();

        ancestors.Remove(name);
        return new BranchNode(name, pullRequest, children);
    }
}
