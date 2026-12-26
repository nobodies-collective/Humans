using Humans.DemoData.Barrios;
using Humans.DemoData.Events;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Teams.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.EarlyEntry;

/// <summary>
/// Who may enter before the gate opens because a team asked for it. Barrios and build shifts let people in early too;
/// the roster adds all three up.
/// </summary>
internal static class EarlyEntryScenes
{
    private const string Setup = "Gate setup";

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-420, "Last year's gate crew may enter early", async world =>
        {
            foreach (var person in Crew(world, joinedBefore: -430, 4))
                await GiveAsync(world, person, world.LastGate.PlusDays(-3), Setup, EventScenes.LastYear);
        }),
        new(-89, "The gate crew may enter early", async world =>
        {
            foreach (var person in Crew(world, joinedBefore: -95, 9))
                await GiveAsync(world, person, world.Gate.PlusDays(-3), Setup, EventScenes.ThisYear);
            await GiveAsync(world, world.Cast["gate-lead"].Id, world.Gate.PlusDays(-10), "Fence and power with Infrastructure", EventScenes.ThisYear);
            await GiveAsync(world, world.Cast["gate-second"].Id, world.Gate.PlusDays(-3), Setup, EventScenes.ThisYear);
        }),
        new(-86, "Somebody is let in twice", async world =>
        {
            var season = await BarrioScenes.SeasonAsync(world, BarrioPlans.Of(BarrioPlans.Loud), EventScenes.ThisYear);
            await GiveAsync(world, season.ActiveMembers.First(m => m.HasEarlyEntry).UserId, world.Gate.PlusDays(-5), "Test the scanners", EventScenes.ThisYear);
        }),
        new(-78, "The gate crew changes its mind", async world =>
        {
            var team = world.Cast.Id(TeamPlans.Gate);
            await AsGateAsync(world, async teams =>
            {
                var given = (await teams.GetEarlyEntryGrantsForTeamAsync(team)).Where(g => g.EventSettingsId == world.Cast.Id(EventScenes.ThisYear)).ToList();
                var crew = Crew(world, joinedBefore: -95, 9);
                Done(await teams.EditEarlyEntryGrantAsync(team, given.Single(g => g.UserId == crew[0]).Id, world.Gate.PlusDays(-4), "Gate setup, brings the van", world.Cast.Id(EventScenes.ThisYear)));
                Done(await teams.RemoveEarlyEntryGrantAsync(team, given.Single(g => g.UserId == crew[8]).Id));
            });
        }),
    ];

    private static List<Guid> Crew(World world, int joinedBefore, int count) =>
        [.. TeamScenes.Members(TeamPlans.Of(TeamPlans.Gate)).Where(p => p.Joined < joinedBefore).Take(count).Select(p => world.Cast[p.Role].Id)];

    private static Task GiveAsync(World world, Guid person, LocalDate day, string why, string atEvent) => AsGateAsync(world, async teams =>
        Done(await teams.AddEarlyEntryGrantAsync(world.Cast.Id(TeamPlans.Gate), person, day, why, world.Cast.Id(atEvent))));

    private static Task AsGateAsync(World world, Func<ITeamManagementService, Task> act) =>
        world.AsAsync(world.Cast["gate-lead"], services => act(services.GetRequiredService<ITeamManagementService>()));

    private static void Done(TeamEarlyEntryMutationResult result) => World.Require(result.Refusal is null, $"Early entry was refused: {result.Refusal}");
}
