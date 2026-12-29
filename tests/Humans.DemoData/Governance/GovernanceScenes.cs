using Humans.DemoData.Legal;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Google.Contracts;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Governance;

/// <summary>
/// People ask to become Colaborador or Asociado, and the board votes on them every few weeks. Terms end on the last day
/// of an odd year, so who has to ask again, and when, depends on the date the story is told.
/// </summary>
internal static class GovernanceScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. ApplicationPlans.All.Select((plan, i) => new Scene(plan.Day, "Somebody applies to the board", world => ApplyAsync(world, plan))
        {
            // After the round of the terms, so nobody asks for the same thing twice.
            Time = new LocalTime(12, 0).PlusMinutes(i * 53 % 540),
        }),
        .. ApplicationPlans.All.Where(p => p.WithdrawnOn is not null).Select(plan =>
            new Scene(plan.WithdrawnOn!.Value, "Somebody takes an application back", world => WithdrawAsync(world, plan))),
        .. ApplicationPlans.Meetings.Select(day => new Scene(day, "The board meets", MeetAsync) { Time = new LocalTime(20, 0) }),
        new(ApplicationPlans.LastMeeting + 12, "The board starts on the next applications", world => VoteAsync(world)) { Time = new LocalTime(22, 30) },
        .. Enumerable.Range(0, 24).Select(month => new Scene(-775 + month * 30, "Terms end", EndTermsAsync) { Time = new LocalTime(9, 0) }),

        new(-760, "The board gets a group and a folder", async world =>
        {
            LegalTexts.Statutes.Publish(world.Legal);
            await LinkAsync(world, GovernanceBody.Board, "junta",
                ("https://drive.google.com/drive/folders/Actas-de-la-junta", DrivePermissionLevel.ContentManager),
                ("https://docs.google.com/spreadsheets/d/Libro-de-socios/edit", DrivePermissionLevel.Contributor));
            await LinkAsync(world, GovernanceBody.Asociados, "asociados",
                ("https://drive.google.com/drive/folders/Asambleas-generales", DrivePermissionLevel.Viewer),
                ("https://drive.google.com/drive/folders/Cuentas-anuales", DrivePermissionLevel.Commenter));
            await LinkAsync(world, GovernanceBody.Colaboradores, "colaboradores");
        }),
        new(-698, "The first elected people take their seats", async world =>
        {
            await PeopleScenes.SeatAsync(world, NamedPeople.FormerOrganiser, "VicePresident");
            await PeopleScenes.SeatAsync(world, "wellness-lead", position: null);
        }),
        new(-284, "The board changes after the assembly", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            await browser.SubmitAsync("/Governance/Board",
                $"form[action$='/Board/End']:has([value='{world.Cast[NamedPeople.FormerOrganiser].Id}'])");
            await PeopleScenes.SeatAsync(world, "power-lead", position: null);
        }),

        .. AssemblyScenes.All,
    ];

    /// <summary>Who may vote in the assembly, in the order they became Asociado.</summary>
    public static IEnumerable<string> Voters => Of(MembershipTier.Asociado);

    /// <summary>Who is asked for advice.</summary>
    public static IEnumerable<string> Advisers => Of(MembershipTier.Colaborador);

    private static IEnumerable<string> Of(MembershipTier tier) => ApplicationPlans.All
        .Where(p => p.Tier == tier && p.Refusal is null && p.WithdrawnOn is null).Select(p => p.Who).Distinct(StringComparer.Ordinal);

    private static Task ApplyAsync(World world, ApplicationPlan plan) => ApplyAsync(world, plan, plan.Why);

    private static async Task ApplyAsync(World world, ApplicationPlan plan, string why)
    {
        var browser = await world.BrowseAsync(world.Cast[plan.Who]);
        (string, string)[] asociado = plan.Tier is not MembershipTier.Asociado ? [] :
        [
            ("SignificantContribution", plan.Did!), ("RoleUnderstanding", ApplicationPlans.Understanding(PeopleScenes.Of(plan.Who).Language)),
            .. Enum.GetValues<AsociadoCriteria>().Where(c => c != AsociadoCriteria.None && plan.Because.HasFlag(c)).Select(c => ("AsociadoCriteria", $"{c}")),
        ];
        await browser.SubmitAsync("/Governance/Applications/Create", "form[action$='/Applications/Create']",
            [("MembershipTier", $"{plan.Tier}"), ("Motivation", why), ("AdditionalInfo", plan.More ?? ""), ("ConfirmAccuracy", "true"), .. asociado]);
    }

    private static async Task WithdrawAsync(World world, ApplicationPlan plan)
    {
        var person = world.Cast[plan.Who];
        var waiting = (await ApplicationsAsync(world, person.Id)).Single(a => a.Status == ApplicationStatus.Submitted);
        var browser = await world.BrowseAsync(person);
        await browser.SubmitAsync($"/Governance/Applications/Details/{waiting.Id}", "form[action*='/Withdraw/']");
    }

    /// <summary>The board talks about everything that waits, two of them vote, and the founder writes down what was decided.</summary>
    private static async Task MeetAsync(World world)
    {
        var waiting = await world.AsAsync(world.Cast[NamedPeople.Chair], services => services
            .GetRequiredService<ApplicationDecisionService>().GetBoardVotingDashboardAsync());
        foreach (var application in waiting.Applications)
        {
            var refusal = ApplicationPlans.All
                .Where(p => p.Tier == application.MembershipTier && world.Cast.Find(p.Who)?.Id == application.UserId)
                .Where(p => world.At(p.Day, LocalTime.Midnight) <= application.SubmittedAt)
                .MaxBy(p => p.Day)?.Refusal;
            foreach (var member in new[] { NamedPeople.Chair, NamedPeople.Treasurer })
                await VoteAsync(world, member, application.ApplicationId, refusal is null ? VoteChoice.Yay : VoteChoice.No);

            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            await browser.SubmitAsync($"/Governance/BoardVoting/{application.ApplicationId}", "form[action$='/Finalize']",
                ("BoardMeetingDate", LocalDatePattern.Iso.Format(world.Today)), ("DecisionNote", refusal ?? ""), ("Approved", refusal is null ? "true" : "false"));
        }
    }

    /// <summary>What board members already think about the applications for the next meeting.</summary>
    private static async Task VoteAsync(World world)
    {
        foreach (var plan in ApplicationPlans.All.Where(p => p.Votes.Length > 0))
        {
            // The last ones come in after the board has looked.
            if (plan.Day > ApplicationPlans.LastMeeting + 12)
                continue;
            var waiting = (await ApplicationsAsync(world, world.Cast[plan.Who].Id)).Single(a => a.Status == ApplicationStatus.Submitted);
            foreach (var (i, said) in plan.Votes.Index())
            {
                if (said is { } vote)
                    await VoteAsync(world, ApplicationPlans.Board[i], waiting.Id, vote, plan.Notes.ElementAtOrDefault(i));
            }
        }
    }

    private static Task VoteAsync(World world, string member, Guid application, VoteChoice vote, string? note = null) =>
        world.AsAsync(world.Cast[member], async services =>
        {
            var voted = await services.GetRequiredService<ApplicationDecisionService>().CastBoardVoteAsync(application, vote, note);
            World.Require(voted.Success, $"{member} could not vote: {voted.ErrorKey}.");
        });

    /// <summary>The app warns whose term ends soon and ends what is over; most people ask for another term.</summary>
    private static async Task EndTermsAsync(World world)
    {
        await world.RunJobAsync("governance-term-renewal-reminder");
        await world.RunJobAsync("governance-membership-tier-expiry");

        foreach (var plan in ApplicationPlans.All.Where(p => !p.Lapses && p.Refusal is null && p.WithdrawnOn is null).DistinctBy(p => (p.Who, p.Tier)))
        {
            if (world.Cast.Find(plan.Who) is not { } person)
                continue;
            var applications = await ApplicationsAsync(world, person.Id);
            var last = applications.Where(a => a.Status == ApplicationStatus.Approved).MaxBy(a => a.TermExpiresAt);
            if (last is null || last.MembershipTier != plan.Tier || last.TermExpiresAt > world.Today.PlusDays(75)
                || applications.Any(a => a.Status == ApplicationStatus.Submitted) || AsksForMore(world, plan.Who))
                continue;
            await ApplyAsync(world, plan with { More = null }, ApplicationPlans.Again(PeopleScenes.Of(plan.Who).Language));
        }
    }

    /// <summary>
    /// The board takes one application at a time, and terms end by the calendar, not by the story: the end of one can fall
    /// just before the day somebody asks for more.
    /// </summary>
    private static bool AsksForMore(World world, string who)
    {
        var today = Period.Between(world.Gate, world.Today, PeriodUnits.Days).Days;
        var meeting = ApplicationPlans.Meetings.FirstOrDefault(day => day >= today, int.MaxValue);
        return ApplicationPlans.All.Any(p => string.Equals(p.Who, who, StringComparison.Ordinal) && p.Day >= today && p.Day <= meeting);
    }

    private static Task<IReadOnlyList<UserApplicationSnapshot>> ApplicationsAsync(World world, Guid person) =>
        world.AsAsync(world.Cast[NamedPeople.Founder], services => services.GetRequiredService<IGovernanceManagement>().GetUserApplicationsAsync(person));

    private static async Task LinkAsync(World world, GovernanceBody body, string group, params (string Url, DrivePermissionLevel Level)[] files)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync($"/Governance/{body}", "form[action$='/Group']", ("prefix", group));
        foreach (var (url, level) in files)
            await browser.SubmitAsync($"/Governance/{body}", "form[action$='/Files/Add']", ("url", url), ("level", $"{level}"));
    }
}
