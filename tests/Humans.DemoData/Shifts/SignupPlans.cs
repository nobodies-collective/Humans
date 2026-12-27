using Humans.DemoData.People;
using Humans.DemoData.Teams;

namespace Humans.DemoData.Shifts;

internal enum Ending
{
    /// <summary>They are on the shift. Where a coordinator decides, the coordinator said yes.</summary>
    Confirmed,

    /// <summary>The coordinator hasn't answered yet.</summary>
    Waiting,

    Refused,

    /// <summary>They took their name off again.</summary>
    Bailed,

    /// <summary>A coordinator put them there.</summary>
    Placed,
}

/// <summary>
/// Somebody takes shifts of one rota on <paramref name="On"/>, a day counted from this year's gate opening: several
/// whole days in a row, or one shift.
/// </summary>
internal sealed record SignupPlan(Character Person, IReadOnlyList<ShiftPlan> Shifts, int On, Ending Ending)
{
    public RotaPlan Rota => Shifts[0].Rota;
}

/// <summary>
/// Who takes which shift. Most people take one or two or none, a few take many, and nobody is in two places at once.
/// Always the same, because it is drawn from numbers that don't change.
/// </summary>
internal static class SignupPlans
{
    public const int Opened = -95;
    public const int OpenedLastYear = -425;

    /// <summary>Signups stop yesterday: today is for whoever opens the app.</summary>
    private const int LastDay = -71;

    private const int KeenShifts = 9;

    public static readonly IReadOnlyList<SignupPlan> All = [.. Draw(isLastYear: false), .. Draw(isLastYear: true)];

    private static List<SignupPlan> Draw(bool isLastYear)
    {
        var opened = isLastYear ? OpenedLastYear : Opened;
        var people = PeopleScenes.Everybody
            .Where(p => p.Standing is Standing.Active && p.Joined < (isLastYear ? opened : LastDay - 1) && !IsGone(p.Role))
            .ToList();
        var taken = people.ToDictionary(p => p.Role, _ => new List<ShiftPlan>(), StringComparer.Ordinal);
        var asked = people.ToDictionary(p => p.Role, _ => 0, StringComparer.Ordinal);
        var plans = new List<SignupPlan>();

        foreach (var rota in RotaPlans.All.Where(r => r.IsLastYear == isLastYear))
        {
            var team = TeamPlans.Of(rota.Team);
            var members = TeamScenes.Members(team).Select(p => p.Role).Concat(team.Leads).ToHashSet(StringComparer.Ordinal);
            foreach (var block in Blocks(rota))
            {
                var draw = plans.Count + 1;
                var person = people
                    .Where(p => asked[p.Role] < Appetite(p, members.Contains(p.Role))
                        && !taken[p.Role].Exists(shift => block.Any(shift.Overlaps)))
                    .OrderBy(p => p.Role is NamedPeople.Keen ? 0 : members.Contains(p.Role) ? 1 : 2)
                    .ThenBy(p => asked[p.Role]).ThenBy(p => p.Number * 53 * draw % 389)
                    .FirstOrDefault();
                if (person is null)
                    continue;

                asked[person.Role]++;
                taken[person.Role].AddRange(block);
                // Most sign up in the first days, the rest little by little.
                var on = opened + (int)(Math.Pow(draw * 17 % 97 / 97.0, 2) * (LastDay - Opened));
                plans.Add(new SignupPlan(person, block, Math.Max(on, person.Joined + 1), EndingOf(rota, draw)));
            }
        }

        return isLastYear ? plans : [.. plans, .. Undecided(plans, people, taken)];
    }

    /// <summary>What the coordinators still have to answer today, one of them already refused.</summary>
    private static IEnumerable<SignupPlan> Undecided(
        List<SignupPlan> plans, List<Character> people, Dictionary<string, List<ShiftPlan>> taken)
    {
        var newest = people.Where(p => p.Role is NamedPeople.Volunteer).Concat(people.OrderByDescending(p => p.Joined)).Distinct().ToList();
        var next = 0;
        foreach (var rota in RotaPlans.All.Where(r => r is { NeedsApproval: true, IsLastYear: false }))
        {
            var open = rota.Shifts.Where(s => plans.Count(p => p.Shifts.Contains(s)) < rota.Cap).Take(2);
            foreach (var (shift, i) in open.Select((shift, i) => (shift, i)))
            {
                var person = newest.Skip(next).First(p => !taken[p.Role].Exists(shift.Overlaps));
                next = newest.IndexOf(person) + 1;
                yield return new SignupPlan(person, [shift], LastDay - i, i == 1 ? Ending.Refused : Ending.Waiting);
            }
        }
    }

    /// <summary>What there is to take: single shifts, or runs of three to five whole days.</summary>
    private static IEnumerable<IReadOnlyList<ShiftPlan>> Blocks(RotaPlan rota)
    {
        var shifts = rota.Shifts.ToList();
        var places = rota.Cap * rota.Fill;
        if (rota.Slots.Length > 0)
        {
            // A fraction of a place is one place every so many shifts.
            return shifts.SelectMany((shift, i) => Enumerable.Repeat<IReadOnlyList<ShiftPlan>>([shift], (int)((i + 1) * places) - (int)(i * places)));
        }

        var blocks = new List<IReadOnlyList<ShiftPlan>>();
        for (var row = 0; row < (int)Math.Ceiling(places); row++)
        {
            for (var day = row; day < shifts.Count; day += blocks[^1].Count)
                blocks.Add(shifts.GetRange(day, Math.Min(3 + (row + day) % 3, shifts.Count - day)));
        }

        return blocks;
    }

    private static Ending EndingOf(RotaPlan rota, int draw) => (draw % 23) switch
    {
        5 => Ending.Bailed,
        11 or 17 when rota.Slots.Length > 0 && TeamPlans.Of(rota.Team).Leads.Length > 0 => Ending.Placed,
        _ => Ending.Confirmed,
    };

    /// <summary>How many times somebody signs up. Whoever is in the team does a bit more.</summary>
    private static int Appetite(Character person, bool isMember) => person.Role is NamedPeople.Keen
        ? KeenShifts
        : (person.Number % 10) switch
        {
            0 or 1 => 0,
            < 7 => 2,
            < 9 => 3,
            _ => 5,
        } + (isMember ? 2 : 0);

    private static bool IsGone(string role) => role is NamedPeople.FormerOrganiser or NamedPeople.Suspended or NamedPeople.Rejected
        or NamedPeople.SecondAccount or NamedPeople.Leaving or NamedPeople.LeavingToo or NamedPeople.Gone or NamedPeople.Flagged;
}
