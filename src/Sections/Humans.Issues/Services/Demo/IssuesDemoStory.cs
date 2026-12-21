using Humans.Auth.Contracts;
using Humans.Base.Demo;
using Humans.Issues.Contracts;

namespace Humans.Issues.Services.Demo;

internal sealed class IssuesDemoStory(IssuesService issues, ISystemRoleService roles) : IDemoStory
{
    private const string KeyPrefix = "issues:report:";

    public DemoStoryKey Key => new("issues");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var viewer = await GetViewerAsync(world, ct);
        if (!viewer.IsAdmin)
        {
            world.Report("issues: initiating actor no longer holds Admin; demo reports were skipped.");
            return;
        }
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var (key, category, number, title, description) in new[]
                 {
                     ("bug", IssueCategory.Bug, 11, "Demo: missing shade on the map",
                         "Invented demo report.\n\nThe **shade area** should be visible beside the shared kitchen."),
                     ("feature", IssueCategory.Feature, 12, "Demo: shared workshop calendar",
                         "Invented demo request.\n\nShow a calendar of community workshops with links to their teams."),
                 })
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(number), out var reporterId))
                continue;
            await world.EnsureAsync($"{KeyPrefix}{key}",
                async (id, token) => await issues.GetIssueByIdAsync(id, viewer, token) is not null,
                async (id, token) => await issues.CreateIssueAsync(reporterId, category, title, description,
                    null, viewer.UserId, id, null, token)
                    ?? throw new InvalidOperationException("Could not create demo issue for the cast reporter."), ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var viewer = await GetViewerAsync(world, ct);
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            if (!viewer.IsAdmin)
            {
                await world.MarkLeftBehindAsync(key, "Initiating actor no longer holds Admin.", ct);
                continue;
            }
            var issue = await issues.GetIssueByIdAsync(id, viewer, ct);
            if (issue is not null && !issue.Status.IsTerminal())
            {
                var result = await issues.UpdateStatusAsync(id, IssueStatus.Resolved, viewer, ct);
                if (!result.Succeeded)
                {
                    await world.MarkLeftBehindAsync(key, $"resolution refused: {result.ErrorMessage}", ct);
                    continue;
                }
            }
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private async Task<IssueViewer> GetViewerAsync(IDemoWorld world, CancellationToken ct) =>
        new(world.ActorUserId, [.. (await roles.GetActiveForUserAsync(world.ActorUserId, ct)).Select(role => role.RoleName)]);
}
