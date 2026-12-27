using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Governance;

/// <summary>
/// The secretary writes the agenda, the founder announces it and opens the voting, and people vote over a few days. The
/// next assembly is still open: some voted, one of them twice, and many haven't.
/// </summary>
internal static class AssemblyScenes
{
    private const int LastDay = -70;

    public static readonly IReadOnlyList<Scene> All = [.. AssemblyPlans.All.SelectMany(Told)];

    private static IEnumerable<Scene> Told(AssemblyPlan plan)
    {
        yield return new(plan.Drafted, "An assembly is planned", world => DraftAsync(world, plan)) { Time = new LocalTime(16, 0) };
        if (plan.Announced is { } announced)
            yield return new(announced, "An assembly is announced", world => AnnounceAsync(world, plan)) { Time = new LocalTime(11, 0) };
        if (plan.Opened is not { } opened)
            yield break;

        yield return new(opened, "Voting opens", world => OpenAsync(world, plan)) { Time = new LocalTime(12, 0) };
        yield return new(opened, "The first people vote", world => VoteAsync(world, plan, voter => voter % 3 == 0)) { Time = new LocalTime(21, 0) };
        yield return new(opened + 1, "More people vote", async world =>
        {
            await VoteAsync(world, plan, voter => voter % 3 != 0);
            await ChangeTheirMindAsync(world, plan);
        })
        { Time = new LocalTime(19, 0) };

        if (plan.Day >= LastDay)
            yield break;
        yield return new(plan.Day, "An assembly ends", world => CloseAsync(world, plan)) { Time = plan.Time.PlusHours(2) };
        if (plan.Shredded is { } shredded)
        {
            yield return new(shredded, "The ballots are destroyed", world => world.AsAsync(world.Cast[NamedPeople.Secretary], async services =>
                Accepted((await services.GetRequiredService<IAssemblyVoteService>().ShredBallotsAsync(world.Cast.Id(plan.Key))).Result, $"destroy the ballots of {plan.Key}")));
        }
    }

    private static Task DraftAsync(World world, AssemblyPlan plan) => world.AsAsync(world.Cast[NamedPeople.Secretary], async services =>
    {
        var votes = services.GetRequiredService<IAssemblyVoteService>();
        var starts = world.At(plan.Day, plan.Time);
        var assembly = await votes.CreateAssemblyAsync(new GeneralAssemblyDraft(starts, plan.Place, plan.Intro))
            ?? throw new InvalidOperationException($"The app would not plan {plan.Key}.");
        world.Cast.Add(plan.Key, assembly);

        foreach (var (item, i) in plan.Items.Select((item, i) => (item, i)))
        {
            var draft = new AssemblyVoteDraft(item.Name, item.Text ?? [], AssemblyPlans.Official, item.Link,
                item.Role is null ? AssemblyVoteKind.YesNo : AssemblyVoteKind.RankedChoice, item.Majority, item.AlsoAsks, AssemblyDate: null,
                starts.Plus(Duration.FromHours(3)), Candidates(world, item), assembly, AgendaOrder: i + 1, item.Role is null ? null : item.Seats);
            var (made, result) = await votes.CreateDraftAsync(draft);
            Accepted(result, $"put {item.Name[AssemblyPlans.Official]} on the agenda ({await votes.FindDraftProblemAsync(draft)})");
            world.Cast.Add(KeyOf(plan, i), made!.Value);
        }
    });

    private static List<AssemblyVoteDraftOption> Candidates(World world, ItemPlan item) =>
        [.. item.Candidates.Select((who, i) => new AssemblyVoteDraftOption(Key: "", i, Label: new Dictionary<string, string>(StringComparer.Ordinal),
            world.Cast[who].Id, string.Equals(who, item.WithPage, StringComparison.Ordinal) ? $"https://example.org/candidaturas/{who}" : null))];

    private static Task AnnounceAsync(World world, AssemblyPlan plan) => AsFounderAsync(world, async votes =>
        Accepted((await votes.AnnounceAsync(world.Cast.Id(plan.Key), IndicativeAudience.Colaboradores)).Result, $"announce {plan.Key}"));

    private static Task OpenAsync(World world, AssemblyPlan plan) => AsFounderAsync(world, async votes =>
    {
        var (result, refused, _, _) = await votes.OpenAgendaAsync(world.Cast.Id(plan.Key), mailBoardOnly: false);
        Accepted(result, $"open {refused ?? plan.Key}");
    });

    private static async Task VoteAsync(World world, AssemblyPlan plan, Func<int, bool> now)
    {
        foreach (var (item, i) in plan.Items.Select((item, i) => (item, i)))
        {
            var vote = world.Cast.Id(KeyOf(plan, i));
            await VoteAsync(world, vote, item, GovernanceScenes.Voters, now, official: true);
            if (item.AlsoAsks is not IndicativeAudience.None)
                await VoteAsync(world, vote, item, GovernanceScenes.Advisers, now, official: false);
        }
    }

    private static async Task VoteAsync(World world, Guid vote, ItemPlan item, IEnumerable<string> people, Func<int, bool> now, bool official)
    {
        var ballots = item.Ballots.Split(' ');
        var voter = -1;
        foreach (var who in people)
        {
            if (world.Cast.Find(who) is not { } person)
                continue;
            await world.AsAsync(person, async services =>
            {
                var votes = services.GetRequiredService<IAssemblyVoteService>();
                if (await votes.GetVoteForMemberAsync(vote) is not { CanCastBallot: true } open || open.IsOfficial != official)
                    return;
                voter++;
                var ballot = ballots[voter % ballots.Length];
                if (now(voter) && ballot is not "-")
                    await CastAsync(votes, open, item, ballot, person);
            });
        }
    }

    /// <summary>The secretary first abstained on everything she had a say in, and thought better of it.</summary>
    private static async Task ChangeTheirMindAsync(World world, AssemblyPlan plan)
    {
        var person = world.Cast[NamedPeople.Secretary];
        await world.AsAsync(person, async services =>
        {
            var votes = services.GetRequiredService<IAssemblyVoteService>();
            foreach (var (item, i) in plan.Items.Select((item, i) => (item, i)).Where(x => x.item.Role is null))
            {
                if (await votes.GetVoteForMemberAsync(world.Cast.Id(KeyOf(plan, i))) is not { CanCastBallot: true } open)
                    continue;
                await CastAsync(votes, open, item, "blank", person);
                await CastAsync(votes, open, item, "yes", person);
            }
        });
    }

    private static async Task CastAsync(IAssemblyVoteService votes, AssemblyVoteDetail open, ItemPlan item, string ballot, Person person)
    {
        var (choice, ranking) = ballot switch
        {
            "yes" => (AssemblyBallotChoice.Yes, null),
            "no" => (AssemblyBallotChoice.No, null),
            "blank" => (AssemblyBallotChoice.Abstain, null),
            _ => (AssemblyBallotChoice.Ranked, ballot.Select(letter => open.Options.OrderBy(o => o.Order).ElementAt(letter - 'a').Key).ToList()),
        };
        var cast = await votes.CastBallotAsync(open.Id, choice, ranking);
        World.Require(cast is BallotSubmissionOutcome.Recorded, $"{person.Name} could not vote {ballot} on {item.Name[AssemblyPlans.Official]}: {cast}.");
    }

    private static Task CloseAsync(World world, AssemblyPlan plan) => AsFounderAsync(world, async votes =>
    {
        foreach (var (item, i) in plan.Items.Select((item, i) => (item, i)))
        {
            var vote = world.Cast.Id(KeyOf(plan, i));
            if (item.IsPeekedAt)
                await votes.PeekAsync(vote);
            if (item.Cancelled is { } reason)
                Accepted(await votes.CancelAsync(vote, reason), $"cancel {item.Name[AssemblyPlans.Official]}");
        }

        Accepted((await votes.StopAgendaAsync(world.Cast.Id(plan.Key))).Result, $"close {plan.Key}");
    });

    private static Task AsFounderAsync(World world, Func<IAssemblyVoteService, Task> act) =>
        world.AsAsync(world.Cast[NamedPeople.Founder], services => act(services.GetRequiredService<IAssemblyVoteService>()));

    private static string KeyOf(AssemblyPlan plan, int item) => $"{plan.Key}:{item + 1}";

    private static void Accepted(AssemblyVoteActionResult result, string what) =>
        World.Require(result is AssemblyVoteActionResult.Ok, $"The app would not {what}: {result}.");
}
