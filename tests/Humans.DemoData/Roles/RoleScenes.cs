using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Roles.Contracts;
using Humans.Roles.Services;
using Humans.Teams.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.DemoData.Roles;

/// <summary>
/// Roles that do more than carry a name: they open part of the app, have their own Google group, or stay private to the
/// team. Coordinating a team, and the jobs coordinators ask for themselves, come with the teams.
/// </summary>
internal static class RoleScenes
{
    public static readonly IReadOnlyList<Scene> All = [.. RolePlans.All.SelectMany(Told)];

    private static IEnumerable<Scene> Told(RolePlan plan)
    {
        yield return new(plan.Day, "The teams admin adds a role", world => AddAsync(world, plan));
        if (plan.ChangesHands)
        {
            yield return new(plan.Day + 25, "Somebody gives a role back", world => HandOverAsync(world, plan));
        }
        if (plan.StepsDown is { } stepsDown)
        {
            yield return new(stepsDown.Day, "Somebody steps down from a role", world => StepDownAsync(world, plan, stepsDown));
        }
    }

    private static Task AddAsync(World world, RolePlan plan) => world.AsAsync(world.Cast[NamedPeople.TeamsAdmin], async services =>
    {
        var roles = services.GetRequiredService<IRoleManagementService>();
        var role = Done(await roles.CreateAsync(TeamOwner.Of(world.Cast.Id(plan.Team)), new RoleInput(plan.Name, plan.Address, plan.About, plan.Seats.Length,
            plan.Seats, SortOrder: 10, plan.Period, plan.Hours, IsPublic: !plan.IsPrivate, IsCoordinator: false, plan.Allows, plan.Group)));
        world.Cast.Add(KeyOf(plan), role.Id);
        foreach (var holder in Candidates(plan).Take(plan.Filled))
            Done(await roles.AssignAsync(role.Id, world.Cast[holder.Role].Id));
    });

    private static Task HandOverAsync(World world, RolePlan plan) => world.AsAsync(world.Cast[NamedPeople.TeamsAdmin], async services =>
    {
        var roles = services.GetRequiredService<IRoleManagementService>();
        Done(await roles.UnassignAsync(world.Cast.Id(KeyOf(plan)), world.Cast[Candidates(plan).First().Role].Id));
        Done(await roles.AssignAsync(world.Cast.Id(KeyOf(plan)), world.Cast[Candidates(plan).ElementAt(plan.Filled).Role].Id));
    });

    private static Task StepDownAsync(World world, RolePlan plan, StepDownPlan stepsDown) => world.AsAsync(world.Cast[FirstHolder(plan)], async services =>
    {
        var stepDowns = services.GetRequiredService<IRoleStepDownService>();
        var stepDown = Done(await stepDowns.StepDownAsync(world.Cast.Id(KeyOf(plan)), world.Today, suggestedUserId: null));
        world.Cast.Add($"leaving-note:{plan.Name}", stepDown);
        if (stepsDown.Note is { } note)
            Done(await stepDowns.SaveNoteAsync(stepDown, note, finish: true));
    });

    /// <summary>Who got the role first.</summary>
    public static string FirstHolder(string role) => FirstHolder(RolePlans.All.Single(p => string.Equals(p.Name, role, StringComparison.Ordinal)));

    private static string FirstHolder(RolePlan plan) => Candidates(plan).First().Role;

    /// <summary>People who have been in the team for a while, last ones first: the others have the coordinators' jobs.</summary>
    private static IEnumerable<Character> Candidates(RolePlan plan) =>
        TeamScenes.Members(TeamPlans.Of(plan.Team)).Where(p => p.Joined < plan.Day - 60).Reverse();

    private static string KeyOf(RolePlan plan) => $"role:{plan.Team}:{plan.Name}";

    private static Guid Done(StepDownResult result) =>
        result.StepDownId ?? throw new InvalidOperationException($"The stepDown was refused: {result.Refusal}");

    private static RoleInfo Done(RoleResult result) =>
        result.Role ?? throw new InvalidOperationException($"The role was refused: {result.Refusal}");
}
