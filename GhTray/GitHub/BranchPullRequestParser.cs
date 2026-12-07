using System.Text.Json;
using GhTray.Models;

namespace GhTray.GitHub;

internal static class BranchPullRequestParser
{
    public static IReadOnlyList<BranchPullRequest> Parse(string prListJson)
    {
        using var document = JsonDocument.Parse(prListJson);
        var pullRequests = new List<BranchPullRequest>();

        foreach (var element in document.RootElement.EnumerateArray())
        {
            // A fork's head branch name says nothing about the branches in this repository.
            if (element.TryGetProperty("isCrossRepository", out var isFork) && isFork.ValueKind == JsonValueKind.True) continue;

            pullRequests.Add(new BranchPullRequest(
                element.GetProperty("headRefName").GetString() ?? "",
                element.GetProperty("baseRefName").GetString() ?? "",
                element.GetProperty("number").GetInt32(),
                element.GetProperty("title").GetString() ?? "",
                element.GetProperty("url").GetString() ?? "",
                element.TryGetProperty("author", out var author) && author.TryGetProperty("login", out var login) ? login.GetString() ?? "" : "",
                element.TryGetProperty("isDraft", out var isDraft) && isDraft.ValueKind == JsonValueKind.True));
        }

        return pullRequests;
    }
}
