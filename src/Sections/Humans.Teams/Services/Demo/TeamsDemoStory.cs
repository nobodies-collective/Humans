using Humans.Base.Demo;
using Humans.Roles.Contracts;
using Humans.Teams.Contracts;

namespace Humans.Teams.Services.Demo;

/// <summary>
/// The demo departments of <see cref="TeamsDemo.Teams"/>, each staffed by active cast volunteers, two of them its
/// coordinators. Membership is checked on every run, so a member a tester removed comes back.
/// </summary>
internal sealed class TeamsDemoStory(
    ITeamSeeding teams, ITeamDemoWrites demoWrites, ITeamService teamReads, IRoleService roles, IRoleSeeding roleSeeding) : IDemoStory
{
    private const string NameSuffix = " (demo)";
    private const int CoordinatorCount = 2;
    private const string SensitiveTeamKey = TeamsDemo.TeamKeyPrefix + "consent";
    private const string EarlyEntryTeamKey = TeamsDemo.TeamKeyPrefix + "gate";
    private const string IllustratedTeamKey = TeamsDemo.TeamKeyPrefix + "site-operations";
    private const string PageImageName = "site-at-sunrise.webp";

    public DemoStoryKey Key => TeamsDemo.StoryKey;

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var volunteers = Enumerable.Range(1, DemoCast.Size)
            .Where(DemoCast.IsActiveVolunteer)
            .Select(n => crowd.GetValueOrDefault(DemoCast.HumanKey(n)))
            .Where(id => id != Guid.Empty)
            .ToList();

        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        for (var i = 0; i < TeamsDemo.Teams.Count; i++)
        {
            var team = TeamsDemo.Teams[i];
            Guid? parentId = team.ParentKey is null ? null : ids[team.ParentKey];
            ids[team.Key] = await world.EnsureAsync(
                team.Key,
                async (id, token) => await teamReads.GetTeamAsync(id, token) is { IsActive: true },
                (planned, token) => CreateAsync(planned, team, parentId, token),
                ct);

            await ConfigureFeaturesAsync(ids[team.Key], team.Key, world.ActorUserId, ct);

            // Every team draws a different slice of the crowd; parents get more people than subteams.
            var size = team.ParentKey is null ? 10 : 4;
            var members = volunteers.Where((_, index) => index % TeamsDemo.Teams.Count == i).Take(size).ToList();
            await StaffAsync(ids[team.Key], members, world.ActorUserId, ct);
        }

        await IllustratePageAsync(ids[IllustratedTeamKey], world.ActorUserId, ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var made = await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct);

        // Subteams first: a parent with active children stays put.
        foreach (var team in TeamsDemo.Teams.Reverse())
        {
            if (!made.TryGetValue(team.Key, out var teamId))
                continue;

            var result = await demoWrites.RetireTeamAsync(teamId, world.ActorUserId, ct);
            if (result.Succeeded)
                await world.MarkRetiredAsync(team.Key, ct);
            else
                await world.MarkLeftBehindAsync(team.Key, $"deactivation refused: {result.Refusal}", ct);
        }
    }

    private async Task<Guid> CreateAsync(Guid plannedId, DemoTeam team, Guid? parentId, CancellationToken ct)
    {
        var created = await teams.CreateTeamAsync(team.Name + NameSuffix, description: null, requiresApproval: true,
            parentId, cancellationToken: ct, plannedId: plannedId);
        return created.Id;
    }

    private async Task ConfigureFeaturesAsync(Guid teamId, string key, Guid actorUserId, CancellationToken ct)
    {
        var sensitive = string.Equals(key, SensitiveTeamKey, StringComparison.Ordinal);
        var earlyEntry = string.Equals(key, EarlyEntryTeamKey, StringComparison.Ordinal);
        if (!sensitive && !earlyEntry) return;

        var team = await teamReads.GetTeamAsync(teamId, ct)
            ?? throw new InvalidOperationException($"Demo team {teamId} vanished before its features were set.");
        sensitive |= team.IsSensitive;
        earlyEntry |= team.EarlyEntryEnabled;
        if (sensitive == team.IsSensitive && earlyEntry == team.EarlyEntryEnabled) return;

        await teams.UpdateTeamAsync(teamId, team.Name, team.Description, team.RequiresApproval, team.IsActive,
            team.ParentTeamId, team.GoogleGroupPrefix, team.CustomSlug, team.HasBudget, team.IsHidden,
            sensitive, team.IsPromotedToDirectory, earlyEntry, ct, actorUserId);
    }

    private async Task IllustratePageAsync(Guid teamId, Guid actorUserId, CancellationToken ct)
    {
        var team = await teamReads.GetTeamAsync(teamId, ct)
            ?? throw new InvalidOperationException($"Demo team {teamId} vanished before its page was written.");
        if (team.PageContent is not null) return;

        await using var picture = typeof(TeamsDemoStory).Assembly.GetManifestResourceStream(PageImageName)
            ?? throw new InvalidOperationException($"Embedded demo picture {PageImageName} is missing.");
        var added = await demoWrites.AddPageImageAsync(teamId, picture, PageImageName, picture.Length, actorUserId, ct);
        if (added.Image is not { } image)
            throw new InvalidOperationException($"Could not add a demo picture to '{team.Name}': {added.ErrorMessage}");

        var written = await demoWrites.UpdatePageAsync(teamId,
            $"We look after the site from the first stake to the last sweep.\n\n![{image.Label}]({image.Url})",
            [], team.IsPublicPage, team.ShowCoordinatorsOnPublicPage, actorUserId, ct);
        if (!written.Succeeded)
            throw new InvalidOperationException($"Could not write the demo page of '{team.Name}': {written.ErrorMessage}");
    }

    private async Task StaffAsync(Guid teamId, IReadOnlyList<Guid> members, Guid actorUserId, CancellationToken ct)
    {
        var team = await teamReads.GetTeamAsync(teamId, ct)
            ?? throw new InvalidOperationException($"Demo team {teamId} vanished while being staffed.");
        var current = team.Members.Select(m => m.UserId).ToHashSet();

        foreach (var userId in members.Where(id => !current.Contains(id)))
        {
            var added = await demoWrites.AddMemberAsync(teamId, userId, actorUserId, ct);
            if (!added.Succeeded)
                throw new InvalidOperationException($"Could not add a demo member to '{team.Name}': {added.Refusal ?? added.ErrorKey}");
        }

        // A coordinator a tester put in counts: the demo only fills empty seats.
        var owner = TeamOwner.Of(teamId);
        var holders = (await roles.GetRolesAsync(ct)).FirstOrDefault(r => r.IsCoordinator && r.Owner == owner)?.Holders
            .Select(h => h.UserId).ToHashSet() ?? [];
        var missing = members.Where(id => !holders.Contains(id)).Take(Math.Max(0, CoordinatorCount - holders.Count)).ToList();
        if (missing.Count > 0)
            await roleSeeding.SeedCoordinatorsAsync(owner, missing, ct);
    }
}
