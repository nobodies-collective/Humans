using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Tasks.Domain;
using Humans.Tasks.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Tasks;

/// <summary>Coordinators keep the lists of their teams; anybody can take something from them.</summary>
internal static class TaskScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. TaskPlans.All.Select((plan, i) => new Scene(plan.Day, "Coordinators write their lists", world => AddAsync(world, plan))
        {
            Time = new LocalTime(14, 0).PlusMinutes(i * 9),
        }),
        .. TaskPlans.All.SelectMany(plan => plan.TakenBy.Append(plan.TurnedDown?.Who).OfType<string>().Select((who, i) =>
            new Scene(Math.Min(Math.Max(plan.Day, PeopleScenes.Of(who).Joined) + 12 + i * 3, -71), "People take a task", world => TakeAsync(world, plan, who)))),
        .. TaskPlans.All.Where(p => p.TurnedDown is not null).Select(plan =>
            new Scene(-74, "A coordinator says no", world => TurnDownAsync(world, plan))),
        .. TaskPlans.All.SelectMany(plan => plan.Then.Select(then =>
            new Scene(then.Day, "A task moves on", world => MoveAsync(world, plan, then.Status, then.Note)) { Time = new LocalTime(17, 0) })),
    ];

    private static Task AddAsync(World world, TaskPlan plan) => AsLeadAsync(world, plan, async tasks =>
    {
        var added = Done(await tasks.CreateAsync(new TaskInput(world.Cast.Id(plan.Team), plan.Title, plan.About, plan.Event is null ? null : world.Cast.Id(plan.Event),
            DateOf(world, plan, plan.Start), DateOf(world, plan, plan.Due), plan.Priority, plan.Seats, plan.Because is not null, plan.Because, plan.IsHidden)), $"add {plan.Title}");
        world.Cast.Add(KeyOf(plan.Title), added.Id);

        var team = TeamScenes.Members(TeamPlans.Of(plan.Team)).Where(p => p.Joined < plan.Day - 5).ToList();
        // Not the same first people for every task.
        foreach (var person in team.Skip(plan.Title.Length % Math.Max(1, team.Count - plan.Given)).Take(plan.Given))
            Done(await tasks.AssignAsync(added.Id, world.Cast[person.Role].Id), $"give {plan.Title} to {person.Burner}");
        foreach (var earlier in plan.After)
            Done(await tasks.AddDependencyAsync(added.Id, world.Cast.Id(KeyOf(earlier))), $"put {plan.Title} after {earlier}");
    });

    private static Task TakeAsync(World world, TaskPlan plan, string who) => world.AsAsync(world.Cast[who], async services =>
        Done(await services.GetRequiredService<ITaskService>().ClaimAsync(world.Cast.Id(KeyOf(plan.Title))), $"let {who} take {plan.Title}"));

    private static Task TurnDownAsync(World world, TaskPlan plan) => AsLeadAsync(world, plan, async tasks =>
        Done(await tasks.DeclineRequestAsync(world.Cast.Id(KeyOf(plan.Title)), world.Cast[plan.TurnedDown!.Value.Who].Id, plan.TurnedDown.Value.Why), $"turn {plan.TurnedDown} down"));

    private static Task MoveAsync(World world, TaskPlan plan, TaskItemStatus status, string? note) => AsLeadAsync(world, plan, async tasks =>
        Done(await tasks.SetStatusAsync(world.Cast.Id(KeyOf(plan.Title)), status, note), $"make {plan.Title} {status}"));

    private static Task AsLeadAsync(World world, TaskPlan plan, Func<ITaskService, Task> act) =>
        world.AsAsync(world.Cast[TeamPlans.Of(plan.Team).Leads[0]], services => act(services.GetRequiredService<ITaskService>()));

    private static TaskDateInput? DateOf(World world, TaskPlan plan, int? day)
    {
        var gate = plan.Event switch
        {
            EventScenes.LastYear => world.LastGate,
            EventScenes.NextYear => world.Gate.PlusYears(1),
            _ => world.Gate,
        };
        return day is { } days ? new TaskDateInput(!plan.IsFixed, gate.PlusDays(days)) : null;
    }

    private static string KeyOf(string title) => $"task:{title}";

    private static TaskInfo Done(TaskResult result, string what) =>
        result.Task ?? throw new InvalidOperationException($"The app would not {what}: {result.Refusal}.");
}
