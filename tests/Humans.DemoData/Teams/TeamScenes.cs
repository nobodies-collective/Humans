using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Roles.Contracts;
using Humans.Roles.Services;
using Humans.Teams.Contracts;
using Humans.Teams.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using SlotPriority = Humans.Roles.Contracts.SlotPriority;

namespace Humans.DemoData.Teams;

/// <summary>
/// The departments and the teams inside them: who joins, who is let in, who runs them and which seats are still empty.
/// </summary>
internal static class TeamScenes
{
    private const int Founded = -735;
    private const string SitePicture = "site-at-sunrise.webp";

    /// <summary>People ask for these teams this week and nobody has answered yet.</summary>
    private const int Waiting = 3;

    public static readonly IReadOnlyList<Scene> All =
    [
        .. TeamPlans.All.Select((team, i) => new Scene(Founded + i * 3, "Teams are founded", world => FoundAsync(world, team))),
        .. TeamPlans.All.Select(team => new Scene(LeadDay(team), "Teams get coordinators", world => SeatLeadsAsync(world, team)) { Time = new LocalTime(18, 0) }),
        .. TeamPlans.All.SelectMany(Joining),
        .. TeamPlans.All.Where(team => team.Jobs.Length > 0)
            .Select(team => new Scene(-120, "Coordinators describe the jobs they need", world => AddJobsAsync(world, team))),

        .. WaitingForIce().Select((person, i) => new Scene(-73 + i, "Three people ask to help with the ice", world => JoinAsync(world, TeamPlans.Ice, person,
            i == 0 ? "I worked in an ice cream shop. I know what I'm getting into." : null)) { Time = new LocalTime(9, 20) }),
        new(-130, "Site Operations writes its page", WriteSitePageAsync),

        // Hourly in the real app. Nobody in the story looks in between, so a few times is enough.
        .. new[] { -690, -440, -119, -71 }.Select(day => new Scene(day, "The app sorts coordinators into their own team", world => world.AsAppAsync(
            "SystemTeamSyncJob", services => services.GetRequiredService<ISystemTeamSync>().ExecuteAsync())) { Time = new LocalTime(23, 30) }),
    ];

    /// <summary>
    /// Who is in a team besides its coordinators. Drawn once from the people who stay active, a different draw for
    /// every team, so some are in three teams and many in none.
    /// </summary>
    public static IReadOnlyList<Character> Members(TeamPlan team)
    {
        var draw = TeamPlans.All.ToList().IndexOf(team) + 1;
        return [.. Crowd.All
            .Where(p => p.Standing is Standing.Active && p.Joined < -80)
            .OrderBy(p => p.Number * 37 * draw % 211).ThenBy(p => p.Number)
            .Take(team.Size - team.Leads.Length)];
    }

    private static IEnumerable<Character> WaitingForIce()
    {
        var members = Members(TeamPlans.Of(TeamPlans.Ice)).Select(p => p.Role).ToHashSet(StringComparer.Ordinal);
        return Crowd.All.Where(p => p.Standing is Standing.Active && p.Joined < -80 && !members.Contains(p.Role)).Take(Waiting);
    }

    /// <summary>Once the last of the coordinators has signed up, and at the earliest when the team exists.</summary>
    private static int LeadDay(TeamPlan team) => team.Leads
        .Select(lead => PeopleScenes.Of(lead).Joined + 1).Append(Founded + 40).Max();

    private static IEnumerable<Scene> Joining(TeamPlan team) => Members(team).SelectMany(person =>
    {
        var day = Math.Min(Math.Max(person.Joined, LeadDay(team)) + 1 + person.Number * 7 % 50, -75);
        var asks = new Scene(day, "People join teams", world => team.IsHidden
            ? AddAsync(world, team, person)
            : JoinAsync(world, team.Key, person, message: null)) { Time = new LocalTime(12, 0).PlusMinutes(person.Number % 60) };
        return team.RequiresApproval
            ? new[] { asks, new Scene(day + 1, "Coordinators let people in", world => ApproveAsync(world, team, person)) }
            : [asks];
    });

    private static async Task FoundAsync(World world, TeamPlan team)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Teams/Create", "form[action='/Teams/Create']",
            ("Name", team.Name), ("Description", team.About), ("GoogleGroupPrefix", team.Group ?? ""),
            ("RequiresApproval", team.RequiresApproval ? "true" : "false"), ("IsHidden", team.IsHidden ? "true" : "false"),
            ("ParentTeamId", team.Parent is null ? "" : $"{world.Cast.Id(team.Parent)}"));

        var teams = await world.AsAsync(world.Cast[NamedPeople.Founder], services => services.GetRequiredService<ITeamService>().GetTeamsAsync());
        var id = teams.Values.Single(t => string.Equals(t.Name, team.Name, StringComparison.Ordinal) && !t.IsSystemTeam).Id;
        world.Cast.Add(team.Key, id);

        List<(string, string)> features = [];
        if (team.HasBudget) features.Add(("HasBudget", "true"));
        if (team.IsSensitive) features.Add(("IsSensitive", "true"));
        if (team.HasEarlyEntry) features.Add(("EarlyEntryEnabled", "true"));
        if (team.IsPromoted) features.Add(("IsPromotedToDirectory", "true"));
        if (features.Count > 0)
            await browser.SubmitAsync($"/Teams/{id}/Edit", $"form[action$='/{id}/Edit']", [.. features]);
    }

    private static async Task SeatLeadsAsync(World world, TeamPlan team)
    {
        if (team.Leads.Length == 0)
            return;

        await world.AsAsync(world.Cast[NamedPeople.TeamsAdmin], async services =>
        {
            var roles = services.GetRequiredService<IRoleManagementService>();
            var seats = team.Leads.Length + (team.LooksForLead ? 1 : 0);
            var role = Done(await roles.CreateAsync(TeamOwner.Of(world.Cast.Id(team.Key)), new RoleInput("Coordinator", CustomSlug: null,
                "Speaks for the team and looks after the people in it.", seats, [.. Enumerable.Repeat(SlotPriority.Critical, seats)], SortOrder: 0,
                RolePeriod.YearRound, EstimatedHours: 120, IsPublic: true, IsCoordinator: true, PermissionKeys: [])));
            foreach (var lead in team.Leads)
                Done(await roles.AssignAsync(role.Id, world.Cast[lead].Id));
        });
    }

    private static Task AddJobsAsync(World world, TeamPlan team) => world.AsAsync(world.Cast[team.Leads[0]], async services =>
    {
        var roles = services.GetRequiredService<IRoleManagementService>();
        var owner = TeamOwner.Of(world.Cast.Id(team.Key));
        var holders = new Queue<Character>(Members(team).Where(p => p.Joined < -125).Skip(2));
        for (var i = 0; i < team.Jobs.Length; i++)
        {
            var job = team.Jobs[i];
            var role = Done(await roles.CreateAsync(owner, new RoleInput(job.Name, CustomSlug: null, job.About, job.Seats,
                [.. Enumerable.Repeat(job.Priority, job.Seats)], SortOrder: i + 1, job.Period, job.Hours, IsPublic: true, IsCoordinator: false, PermissionKeys: [])));
            for (var seat = 0; seat < job.Filled; seat++)
                Done(await roles.AssignAsync(role.Id, world.Cast[holders.Dequeue().Role].Id));
        }
    });

    private static Task JoinAsync(World world, string team, Character person, string? message) => world.AsAsync(world.Cast[person.Role], async services =>
    {
        var joined = await services.GetRequiredService<ITeamManagementService>().JoinTeamAsync(world.Cast.Id(team), message);
        World.Require(joined.ErrorKey is null, $"{person.Burner} could not join {team}: {joined.ErrorKey}");
    });

    private static Task AddAsync(World world, TeamPlan team, Character person) => world.AsAsync(world.Cast[team.Leads[0]], async services =>
    {
        var added = await services.GetRequiredService<ITeamManagementService>().AddMemberToTeamAsync(world.Cast.Id(team.Key), world.Cast[person.Role].Id);
        World.Require(added.Succeeded, $"{person.Burner} could not be added to {team.Name}: {added.Refusal ?? added.ErrorKey}");
    });

    private static Task ApproveAsync(World world, TeamPlan team, Character person) => world.AsAsync(world.Cast[team.Leads[0]], async services =>
    {
        var teams = services.GetRequiredService<ITeamManagementService>();
        var request = await teams.GetUserPendingRequestAsync(world.Cast.Id(team.Key), world.Cast[person.Role].Id)
            ?? throw new InvalidOperationException($"{person.Burner} has not asked to join {team.Name}.");
        var approved = await teams.ApproveJoinRequestAsync(request.Id, notes: null);
        World.Require(approved.Succeeded, $"{person.Burner} was not let into {team.Name}: {approved.Refusal ?? approved.ErrorKey}");
    });

    private static async Task WriteSitePageAsync(World world)
    {
        var lead = world.Cast["site-lead"];
        var url = await world.AsAsync(lead, async services =>
        {
            await using var picture = typeof(TeamScenes).Assembly.GetManifestResourceStream(SitePicture)!;
            var added = await services.GetRequiredService<ITeamManagementService>()
                .AddPageImageAsync(world.Cast.Id(TeamPlans.SiteOperations), picture, SitePicture, picture.Length);
            return added.Image?.Url ?? throw new InvalidOperationException($"The picture was refused: {added.ErrorMessage}");
        });

        var browser = await world.BrowseAsync(lead);
        await browser.SubmitAsync("/Teams/site-operations/EditPage", "form[action$='/EditPage']",
            ("IsPublicPage", "true"), ("ShowCoordinatorsOnPublicPage", "true"),
            ("PageContent", $"""
                ## What we do

                We look after the site from the first stake to the last sweep. If something is broken, dark or in the way, tell us.

                ![The site at sunrise]({url})

                ## Come and help

                - **Build:** three weeks, all hands welcome
                - **Event:** short rounds, always in pairs
                - **Strike:** the best sunsets of the year
                """),
            ("CallsToAction[0].Text", "See our shifts"), ("CallsToAction[0].Url", "https://example.org/shifts"));
    }

    private static RoleInfo Done(RoleResult result) =>
        result.Role ?? throw new InvalidOperationException($"The role was refused: {result.Refusal}");
}
