using System.Globalization;
using Humans.Camps.Authorization;
using Humans.Camps.Contracts;
using Humans.Camps.Domain;
using Humans.Camps.Services;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Roles.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Barrios;

/// <summary>
/// The barrios of two events. Last year's come back one by one, with new people in them; new ones ask for a place, and
/// not all of them get it.
/// </summary>
internal static class BarrioScenes
{
    private const int LastYearOpened = -598;
    private const int ThisYearOpened = -192;

    /// <summary>Whoever asks from here on has not had an answer yet.</summary>
    private const int LastAnswer = -73;

    private static readonly BarrioPlan[] ThereLastYear = [.. BarrioPlans.All.Where(b => b.WasThere)];
    private static readonly BarrioPlan[] ThisYear = [.. BarrioPlans.All.Where(b => b.Fate is not Fate.StaysHome)];
    private static readonly BarrioPlan[] Let = [.. ThisYear.Where(b => b.Fate is Fate.Active or Fate.Full)];

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-600, "Barrios learn which jobs they need to fill", WriteJobsAsync),
        new(LastYearOpened, "Last year's barrio registration opens", world => OpenAsync(world, EventScenes.LastYear,
            "Tell us how big you are and how loud you are. Three months before the gate the map opens, and from then on names stay as they are.")),
        .. ThereLastYear.Select((barrio, i) => new Scene(LastYearOpened + 6 + i * 4, "Barrios sign up for last year", world => RegisterAsync(world, barrio, EventScenes.LastYear))),
        .. ThereLastYear.Select((barrio, i) => new Scene(LastYearOpened + 8 + i * 4, "Barrios are let in", world => ApproveAsync(world, barrio, EventScenes.LastYear))),
        .. ThereLastYear.SelectMany(barrio => Joining(barrio, EventScenes.LastYear, from: LastYearOpened + 75, until: -375)),
        new(-430, "Last year's barrio names are fixed", world => LockNamesAsync(world, EventScenes.LastYear, world.LastGate.PlusDays(-60))),
        new(-420, "Last year's barrios fill their jobs", world => FillJobsAsync(world, EventScenes.LastYear, ThereLastYear)),
        new(-340, "A job nobody needed is dropped", DropJobAsync),

        new(ThisYearOpened, "This year's barrio registration opens", async world =>
        {
            await OpenAsync(world, EventScenes.ThisYear,
                "**Coming back?** Open your barrio and press *Return*. **New?** Fill in the form; the barrio team reads it within a week.\n\nThe map opens twelve weeks before the gate. Send questions to barrios@example.org.");
            await AsBarrioTeamAsync(world, services => services.GetRequiredService<ICampManagement>().CloseSeasonAsync(world.Cast.Id(EventScenes.LastYear)));
        }),
        .. ThisYear.Where(b => b.WasThere).Select(barrio => new Scene(barrio.Joins, "Barrios come back", world => ReturnAsync(world, barrio))),
        .. ThisYear.Where(b => !b.WasThere).Select(barrio => new Scene(barrio.Joins, "New barrios sign up", world => RegisterAsync(world, barrio, EventScenes.ThisYear))),
        .. ThisYear.Where(b => !b.WasThere && b.Fate is Fate.Active).Select(barrio => new Scene(barrio.Joins + 5, "Barrios are let in", world => ApproveAsync(world, barrio, EventScenes.ThisYear))),
        .. ThisYear.Where(b => b.Fate is not (Fate.Waiting or Fate.Refused)).SelectMany(barrio => Joining(barrio, EventScenes.ThisYear, from: barrio.Joins + 3, until: barrio.Fate is Fate.Withdrawn ? -89 : -71)),

        new(-167, "A barrio changes its name", world => RenameAsync(world, BarrioPlans.All.Single(b => b.FormerName is not null))),
        new(-103, "The barrio team refuses a brand", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.CampsAdmin]);
            await browser.SubmitAsync("/Barrios/Admin", $"form[action$='/Reject/{(await SeasonAsync(world, BarrioPlans.Of(BarrioPlans.Refused), EventScenes.ThisYear)).Id}']",
                ("notes", "We don't host brands or advertising. You are welcome as people, without the cans."));
        }),
        new(-98, "Barrios can bring some people early", GiveSlotsAsync),
        new(-96, "This year's barrio names will be fixed", world => LockNamesAsync(world, EventScenes.ThisYear, world.Gate.PlusDays(-45))),
        new(-92, "Barrios fill their jobs", world => FillJobsAsync(world, EventScenes.ThisYear, [.. Let.Where(b => b.Key is not BarrioPlans.LongName)])),
        new(-90, "Barrios say who comes early", NameEarlyPeopleAsync),
        new(-88, "A barrio calls it off", world => AsLeadAsync(world, BarrioPlans.All.Single(b => b.Fate is Fate.Withdrawn), async (camps, barrio) =>
            Accepted(await camps.WithdrawSeasonAsync(world.Cast.Id(barrio.Key), (await SeasonAsync(world, barrio, EventScenes.ThisYear)).Id), barrio, "withdraw"))),
        new(-80, "Two barrios are full", async world =>
        {
            foreach (var full in Let.Where(b => b.Fate is Fate.Full))
            {
                await AsLeadAsync(world, full, async (camps, barrio) =>
                    Accepted(await camps.MarkSeasonFullAsync(world.Cast.Id(barrio.Key), (await SeasonAsync(world, barrio, EventScenes.ThisYear)).Id), barrio, "say it is full"));
            }
        }),
        new(-79, "Somebody writes to a barrio", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Volunteer]);
            var barrio = await BarrioAsync(world, BarrioPlans.Of(BarrioPlans.Tea));
            await browser.SubmitAsync($"/Barrios/{barrio.Slug}/Contact", "form[action$='/Contact']",
                ("Message", "Hi! I love the four-in-the-morning shift and I own a very large teapot. Do you still have room for one more?"),
                ("IncludeContactInfo", "true"));
        }),

        new(-110, "Free campers get a guide", world => world.AsAsync(world.Cast[NamedPeople.Founder], async services => World.Require(
            await services.GetRequiredService<ICampManagement>().SaveFreeCampingAsync(world.Cast.Id(EventScenes.ThisYear),
                freeWaterUrl: "https://example.org/water", freeCampingMapUrl: "https://example.org/free-camping-map",
                freeCampingGuide: """
                    Free camping is on the east side, between the big oak and the toilets. Leave three metres between tents so a cart can pass.
                    Bring your own shade: there are few trees and they belong to the owls.
                    Quiet from midnight. If you hear music, walk towards it; if you want to sleep, walk away from it.
                    """),
            "The free camping guide was refused."))),
        new(-71, "Ticket holders say where they camp", SayWhereAsync) { Time = new LocalTime(20, 0) },
    ];

    public static async Task<CampInfo> BarrioAsync(World world, BarrioPlan barrio) => await world.AsVisitorAsync(services =>
        services.GetRequiredService<ICampService>().GetCampByIdAsync(world.Cast.Id(barrio.Key)))
        ?? throw new InvalidOperationException($"{barrio.Name} is gone.");

    public static async Task<CampSeasonInfo> SeasonAsync(World world, BarrioPlan barrio, string atEvent) =>
        (await BarrioAsync(world, barrio)).GetSeasonForEvent(world.Cast.Id(atEvent))
        ?? throw new InvalidOperationException($"{barrio.Name} has not signed up for {atEvent}.");

    /// <summary>Whoever runs <paramref name="barrio"/> now.</summary>
    public static Person LeadOf(World world, BarrioPlan barrio) =>
        world.Cast[barrio.IsHandedOver && world.Today > world.Gate.PlusDays(barrio.Joins) ? barrio.Second! : barrio.Lead];

    /// <summary>People ask, and the barrio's lead lets them in two days later. The last ones are still waiting.</summary>
    private static IEnumerable<Scene> Joining(BarrioPlan barrio, string atEvent, int from, int until) => BarrioPlans.Members(barrio)
        .Where(person => person.Joined < until - 4)
        .SelectMany(person =>
        {
            var day = Math.Min(Math.Max(person.Joined + 1, from) + person.Number * 11 % 60, until);
            var asks = new Scene(day, "People join barrios", world => AskAsync(world, barrio, person)) { Time = new LocalTime(13, 0).PlusMinutes(person.Number % 60) };
            var isRefused = barrio.Fate is Fate.Full && person.Number % 7 == 0;
            return day > LastAnswer || atEvent is EventScenes.ThisYear && barrio.Fate is Fate.Withdrawn
                ? new[] { asks }
                : [asks, new Scene(day + 2, "Barrios let people in", world => AnswerAsync(world, barrio, atEvent, person, isYes: !isRefused)) { Time = new LocalTime(9, 0) }];
        });

    private static async Task WriteJobsAsync(World world)
    {
        await AsBarrioTeamAsync(world, services => services.GetRequiredService<ICampRoleService>().SeedSystemRolesAsync());
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.CampsAdmin]);
        foreach (var (job, i) in BarrioPlans.Jobs.Append(BarrioPlans.Dropped).Select((job, i) => (job, i)))
        {
            await browser.SubmitAsync("/Barrios/Admin/Roles/Create", "form[action$='/Roles/Create']",
                ("Name", job.Name), ("Slug", job.Slug), ("Description", job.About), ("SlotCount", Number(job.Seats)),
                ("SizeSteps[0].FromPeople", job.Big is { } big ? Number(big.FromHumans) : ""), ("SizeSteps[0].Places", job.Big is { } more ? Number(more.Seats) : ""),
                ("MinimumRequired", Number(job.Needed)), ("SortOrder", Number((i + 1) * 10)));
        }
    }

    private static async Task DropJobAsync(World world)
    {
        var id = await JobAsync(world, BarrioPlans.Dropped.Slug);
        await AsBarrioTeamAsync(world, services => services.GetRequiredService<ICampRoleService>().DeactivateDefinitionAsync(id));
    }

    private static Task OpenAsync(World world, string atEvent, string info) => AsBarrioTeamAsync(world, async services =>
    {
        var camps = services.GetRequiredService<ICampManagement>();
        await camps.OpenSeasonAsync(world.Cast.Id(atEvent));
        await camps.SetRegistrationInfoAsync(world.Cast.Id(atEvent), info);
    });

    private static Task LockNamesAsync(World world, string atEvent, LocalDate day) => AsBarrioTeamAsync(world, services =>
        services.GetRequiredService<ICampManagement>().SetNameLockDateAsync(world.Cast.Id(atEvent), day));

    private static async Task RegisterAsync(World world, BarrioPlan barrio, string atEvent)
    {
        var name = NameThen(world, barrio);
        await AsLeadAsync(world, barrio, async (camps, _) =>
        {
            var made = await camps.CreateCampAsync(name, barrio.Email, PhoneOf(barrio), webOrSocialUrl: null,
                [.. barrio.Links.Select(url => new CampLink { Url = url })], barrio.IsSwiss, barrio.Times,
                DataOf(barrio, isLastYear: atEvent is EventScenes.LastYear), [.. barrio.OlderNames], world.Cast.Id(atEvent));
            World.Require(made.ErrorKey is null, $"{name} could not sign up: {made.ErrorKey}");

            var id = (await camps.GetAllCampsAsync()).Single(c => c.Seasons.Any(s => string.Equals(s.Name, name, StringComparison.Ordinal))).Id;
            world.Cast.Add(barrio.Key, id);

            var first = BarrioPlans.All.ToList().IndexOf(barrio);
            for (var i = 0; i < barrio.Pictures; i++)
            {
                var picture = BarrioPicture.Draw(first + i * 7);
                Accepted(await camps.UploadImageAsync(id, new MemoryStream(picture), $"barrio-{i + 1}.jpg", "image/jpeg", picture.Length), barrio, "add a picture");
            }
        });
    }

    private static async Task ApproveAsync(World world, BarrioPlan barrio, string atEvent)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.CampsAdmin]);
        await browser.SubmitAsync("/Barrios/Admin", $"form[action$='/Approve/{(await SeasonAsync(world, barrio, atEvent)).Id}']");
    }

    /// <summary>Last year's lead signs up again, joins, and lets somebody else lead: beside them, or in their place.</summary>
    private static async Task ReturnAsync(World world, BarrioPlan barrio)
    {
        var (id, evt) = (world.Cast.Id(barrio.Key), world.Cast.Id(EventScenes.ThisYear));
        await world.AsAsync(world.Cast[barrio.Lead], async services =>
        {
            var camps = services.GetRequiredService<ICampManagement>();
            var back = await camps.OptInToSeasonAsync(id, evt);
            World.Require(back.ErrorKey is null, $"{barrio.Name} could not come back: {back.ErrorKey}");
            var season = (await camps.GetCampByIdAsync(id))!.GetSeasonForEvent(evt)!;
            Accepted(await camps.UpdateSeasonAsync(id, season.Id, DataOf(barrio, isLastYear: false)), barrio, "describe itself");

            if (!barrio.IsHandedOver)
            {
                var joined = await camps.AddCampMemberToActiveSeasonAsync(id, world.Cast[barrio.Lead].Id, eventSettingsId: evt);
                World.Require(joined is AddCampMemberOutcome.Added, $"{barrio.Lead} could not join {barrio.Name}: {joined}");
            }

            if (barrio.Second is null)
                return;

            var roles = services.GetRequiredService<IRoleManagementService>();
            var lead = (await roles.GetRolesAsync()).Single(r => r.IsCoordinator && r.Owner == CampOwner.Of(id));
            var second = await roles.AssignAsync(lead.Id, world.Cast[barrio.Second].Id);
            World.Require(second.Succeeded, $"{barrio.Name} could not make {barrio.Second} a lead: {second.Refusal}");
            if (barrio.IsHandedOver)
            {
                var gone = await roles.UnassignAsync(lead.Id, world.Cast[barrio.Lead].Id);
                World.Require(gone.Succeeded, $"{barrio.Name} could not let {barrio.Lead} go: {gone.Refusal}");
            }
        });
    }

    private static Task RenameAsync(World world, BarrioPlan barrio) => AsLeadAsync(world, barrio, async (camps, _) =>
    {
        var season = await SeasonAsync(world, barrio, EventScenes.ThisYear);
        Accepted(await camps.UpdateCampAsync(new CampUpdateInput(world.Cast.Id(barrio.Key), barrio.Email, PhoneOf(barrio), WebOrSocialUrl: null,
            Links: [], barrio.IsSwiss, barrio.Times, HideHistoricalNames: false, season.Id, barrio.Name, DataOf(barrio, isLastYear: false))), barrio, "change its name");
    });

    private static Task AskAsync(World world, BarrioPlan barrio, Character person) => world.AsAsync(world.Cast[person.Role], async services =>
    {
        var asked = await services.GetRequiredService<ICampManagement>().RequestCampMembershipAsync(world.Cast.Id(barrio.Key));
        World.Require(asked.NoticeLevel is CampMemberRequestNoticeLevel.Success, $"{person.Burner} could not ask to join {barrio.Name}: {asked.MessageKey}");
    });

    private static Task AnswerAsync(World world, BarrioPlan barrio, string atEvent, Character person, bool isYes) => AsLeadAsync(world, barrio, async (camps, _) =>
    {
        var id = world.Cast.Id(barrio.Key);
        var member = await MemberAsync(world, barrio, atEvent, person);
        var answered = isYes ? await camps.ApproveCampMemberAsync(id, member.Id) : await camps.RejectCampMemberAsync(id, member.Id);
        World.Require(answered.Succeeded, $"{barrio.Name} could not answer {person.Burner}: {answered.ErrorMessage}");
    });

    /// <summary>Most jobs find somebody. The holes are what the compliance page is for.</summary>
    private static async Task FillJobsAsync(World world, string atEvent, IReadOnlyList<BarrioPlan> barrios)
    {
        foreach (var (barrio, n) in barrios.Select((barrio, n) => (barrio, n)))
        {
            var season = await SeasonAsync(world, barrio, atEvent);
            var people = season.ActiveMembers;
            await world.AsAsync(LeadOf(world, barrio), async services =>
            {
                var roles = services.GetRequiredService<IRoleManagementService>();
                var jobs = (await roles.GetRolesAsync()).Where(r => r.Owner == CampSeasonOwner.Of(season.Id)).ToDictionary(r => r.Name, StringComparer.Ordinal);
                for (var i = 0; i < BarrioPlans.Jobs.Count; i++)
                {
                    if (!jobs.TryGetValue(BarrioPlans.Jobs[i].Name, out var job))
                        continue;
                    var hands = (n * 3 + i) % 5 == 0 ? 0 : (n + i) % 3 == 0 ? job.SlotCount : 1;
                    foreach (var person in people.Skip(i % Math.Max(people.Count, 1)).Take(hands))
                        await GiveAsync(job.Id, person.UserId);
                }

                if (n % 2 == 0 && people.Count > 1)
                    await GiveAsync(jobs[CampSystemRoles.WorkshopLeadName].Id, people[^1].UserId);

                async Task GiveAsync(Guid roleId, Guid userId)
                {
                    var given = await roles.AssignAsync(roleId, userId);
                    World.Require(given.Succeeded, $"{barrio.Name} could not give out a job: {given.Refusal}");
                }
            });
        }
    }

    private static async Task GiveSlotsAsync(World world)
    {
        foreach (var barrio in Let.Where(b => b.EarlyEntry.Slots > 0))
        {
            var season = await SeasonAsync(world, barrio, EventScenes.ThisYear);
            await AsBarrioTeamAsync(world, async services =>
            {
                var set = await services.GetRequiredService<ICampManagement>().SetCampSeasonEeSlotCountAsync(season.Id, barrio.EarlyEntry.Slots);
                World.Require(set.Succeeded, $"{barrio.Name} got no early entry: {set.ErrorMessage}");
            });
        }
    }

    private static async Task NameEarlyPeopleAsync(World world)
    {
        foreach (var plan in Let.Where(b => b.EarlyEntry.Named > 0))
        {
            var people = (await SeasonAsync(world, plan, EventScenes.ThisYear)).ActiveMembers;
            await AsLeadAsync(world, plan, async (camps, barrio) =>
            {
                foreach (var person in people.Take(barrio.EarlyEntry.Named))
                {
                    var given = await camps.SetEarlyEntryAsync(world.Cast.Id(barrio.Key), person.Id, granted: true);
                    World.Require(given is SetEarlyEntryOutcome.Success, $"{barrio.Name} could not let somebody in early: {given}");
                }
            });
        }
    }

    /// <summary>Only people with a ticket are asked. Some camp alone, some would rather not say, some haven't answered.</summary>
    private static async Task SayWhereAsync(World world)
    {
        var evt = world.Cast.Id(EventScenes.ThisYear);
        var homes = Let.SelectMany(barrio => BarrioPlans.Members(barrio).Select(person => (person.Role, barrio.Key)))
            .Concat(Let.Select(barrio => (Role: barrio.IsHandedOver ? barrio.Second! : barrio.Lead, barrio.Key)))
            .ToDictionary(home => home.Role, home => home.Key, StringComparer.Ordinal);
        foreach (var person in PeopleScenes.Everybody.Where(p => p.Standing is Standing.Active && p.Joined < -74 && p.Number % 5 > 0
            && p.Role is not (NamedPeople.Suspended or NamedPeople.Rejected or NamedPeople.SecondAccount or NamedPeople.Leaving or NamedPeople.LeavingToo or NamedPeople.Gone)))
        {
            await world.AsAsync(world.Cast[person.Role], async services =>
            {
                var camps = services.GetRequiredService<ICampManagement>();
                if (await camps.GetMyPlanAsync() is null)
                    return;

                Guid? home = homes.TryGetValue(person.Role, out var key) ? world.Cast.Id(key) : null;
                var seen = (person.Number % 4) switch
                {
                    0 => CampingVisibility.Private,
                    1 => CampingVisibility.Group,
                    _ => CampingVisibility.Everyone,
                };
                var choice = home is not null ? CampingChoice.Named : person.Number % 11 == 1 ? CampingChoice.Decline : CampingChoice.Free;
                var refusal = await camps.DeclareCampingAsync(evt, choice, seen, home);
                World.Require(refusal is null, $"{person.Burner} could not say where they camp: {refusal}");
            });
        }
    }

    private static Task AsBarrioTeamAsync(World world, Func<IServiceProvider, Task> act) => world.AsAsync(world.Cast[NamedPeople.CampsAdmin], act);

    private static Task AsLeadAsync(World world, BarrioPlan barrio, Func<ICampManagement, BarrioPlan, Task> act) =>
        world.AsAsync(LeadOf(world, barrio), services => act(services.GetRequiredService<ICampManagement>(), barrio));

    private static Task<Guid> JobAsync(World world, string slug) => world.AsVisitorAsync(async services =>
        (await services.GetRequiredService<ICampRoleService>().GetDefinitionBySlugAsync(slug)
            ?? throw new InvalidOperationException($"There is no barrio job {slug}.")).Id);

    private static async Task<CampSeasonMemberInfo> MemberAsync(World world, BarrioPlan barrio, string atEvent, Character person) =>
        (await SeasonAsync(world, barrio, atEvent)).Members.Single(m => m.UserId == world.Cast[person.Role].Id);

    private static CampSeasonData DataOf(BarrioPlan barrio, bool isLastYear) => new(
        barrio.Long, barrio.Short, barrio.Languages, barrio.Accepting, barrio.Kids, barrio.KidsVisiting, barrio.KidsArea,
        barrio.Stage, barrio.Performances, [.. barrio.Vibes], barrio.Playspace,
        isLastYear ? Math.Max(barrio.Humans * 4 / 5, 5) : barrio.Humans, barrio.Space, barrio.Sound, barrio.Grid);

    private static string NameThen(World world, BarrioPlan barrio) =>
        barrio.FormerName is { } former && world.Today < world.Gate.PlusDays(-167) ? former : barrio.Name;

    private static string PhoneOf(BarrioPlan barrio) =>
        string.Create(CultureInfo.InvariantCulture, $"+447700900{BarrioPlans.All.ToList().IndexOf(barrio) + 700:D3}");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Accepted(CampUpdateResult result, BarrioPlan barrio, string what) =>
        World.Require(result.Succeeded, $"{barrio.Name} could not {what}: {result.ErrorKey}");
}
