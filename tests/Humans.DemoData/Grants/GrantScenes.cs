using System.Globalization;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.DemoData.Tickets;
using Humans.Didit.Contracts;
using Humans.Grants.Domain;
using Humans.Grants.Services;
using Humans.Tickets.Domain.Checkout;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Grants;

/// <summary>
/// People are entitled to something: a cheaper ticket, a place on site before everybody else. Some of it is given by
/// hand, some by an admin who was told in private, and some by the app after a look at an identity card.
/// </summary>
internal static class GrantScenes
{
    /// <summary>Looks after the grants, besides the welfare of everybody.</summary>
    private const string Admin = "wellness-lead";

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-560, "Somebody takes over the grants", world => PeopleScenes.GiveRoleAsync(world, Admin, "GrantsAdmin")),
        .. GrantPlans.All.SelectMany(Told),
        // The sale opened half an hour ago, and nobody has bought yet.
        new(TicketPlans.Opened, "Grants get their price", PriceAsync) { Time = new LocalTime(8, 30) },
        new(TicketPlans.Opened, "Two people show their identity card", ShowCardsAsync) { Time = new LocalTime(8, 40) },
    ];

    private static IEnumerable<Scene> Told(EntitlementPlan plan)
    {
        yield return new Scene(plan.Day, "A kind of grant is set up", world => SetUpAsync(world, plan)) { Time = new LocalTime(18, 0) };
        if (plan.To.Length > 0)
            yield return new Scene(plan.Day, "People are given grants", world => GiveAsync(world, plan, plan.To, until: null)) { Time = new LocalTime(19, 0) };
        foreach (var late in plan.Later.GroupBy(l => (l.Day, l.Until)))
            yield return new Scene(late.Key.Day, "People are given grants", world => GiveAsync(world, plan, [.. late.Select(l => l.Who)], late.Key.Until)) { Time = new LocalTime(19, 0) };
        foreach (var lost in plan.Lost)
            yield return new Scene(lost.Day, "A grant is taken back", world => TakeBackAsync(world, plan, lost)) { Time = new LocalTime(19, 0) };
        if (plan.ClosedOn is { } closed)
            yield return new Scene(closed, "A kind of grant is over", world => CloseAsync(world, plan));
    }

    private static async Task SetUpAsync(World world, EntitlementPlan plan)
    {
        var browser = await world.BrowseAsync(world.Cast[Admin]);
        var page = await browser.SubmitAsync("/Grants/Admin/New", "form[action$='/Grants/Admin/New']",
        [
            ("Name", plan.Name),
            ("EventSettingsId", world.Cast.Id(plan.Event).ToString()),
            ("Entitles", plan.Entitles),
            ("Description", plan.Description),
            ("IssuedBy", (plan.Source is null ? GrantIssuer.Managers : GrantIssuer.Source).ToString()),
            ("SourceKey", plan.Source ?? ""),
            ("GrantsExpireOn", DayOf(world, plan.Until)),
            .. plan.Managers.Select((who, i) => (string.Create(CultureInfo.InvariantCulture, $"ManagerUserIds[{i}]"), world.Cast[who].Id.ToString())),
        ]);
        // It goes on to the new program's own page.
        world.Cast.Add(KeyOf(plan), Guid.Parse(page.Location.PathName.Split('/')[^1]));
    }

    private static async Task CloseAsync(World world, EntitlementPlan plan)
    {
        var browser = await world.BrowseAsync(world.Cast[Admin]);
        await browser.SubmitAsync($"{UrlOf(world, plan)}/Edit", "form[action$='/Edit']", ("Status", nameof(GrantProgramStatus.Closed)));
    }

    private static async Task GiveAsync(World world, EntitlementPlan plan, IReadOnlyList<string> people, int? until)
    {
        if (plan.Source is null)
        {
            var manager = await world.BrowseAsync(world.Cast[plan.Managers.FirstOrDefault() ?? Admin]);
            await manager.SubmitAsync(UrlOf(world, plan), "form[action$='/Issue']",
                [("expiresOn", DayOf(world, until)), .. people.Select((who, i) => (string.Create(CultureInfo.InvariantCulture, $"userIds[{i}]"), world.Cast[who].Id.ToString()))]);
            return;
        }

        // It says something private about somebody, so only an admin may.
        var founder = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        foreach (var who in people)
            await founder.SubmitAsync("/LowIncome/Admin", "form[action$='/LowIncome/Admin/Grant']", ("userId", world.Cast[who].Id.ToString()));
    }

    private static async Task TakeBackAsync(World world, EntitlementPlan plan, LossPlan lost)
    {
        var person = world.Cast[lost.Who].Id;
        if (plan.Source is GrantPlans.LowIncome)
        {
            var founder = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            await founder.SubmitAsync("/LowIncome/Admin", "form[action$='/LowIncome/Admin/Remove']", ("userId", person.ToString()), ("reason", lost.Reason));
            return;
        }

        var program = await world.AsAsync(world.Cast[Admin], services => services.GetRequiredService<IGrantManagement>().GetProgramAsync(world.Cast.Id(KeyOf(plan))));
        var grant = program!.Grants.Single(g => g.UserId == person).Id;
        var manager = await world.BrowseAsync(world.Cast[plan.Managers.FirstOrDefault() ?? Admin]);
        await manager.SubmitAsync(UrlOf(world, plan), $"form[action$='/{grant}/Revoke']", ("reason", lost.Reason));
    }

    private static async Task PriceAsync(World world)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
        var rules = new[]
        {
            (Plan: GrantPlans.CheapTicket, Kind: TicketPriceRuleKind.ClassPrice, Euros: "60.00", Label: "Low income"),
            (Plan: GrantPlans.Under26, Kind: TicketPriceRuleKind.ClassPrice, Euros: "90.00", Label: "Under 26"),
            (Plan: GrantPlans.BuildCrew, Kind: TicketPriceRuleKind.Discount, Euros: "40.00", Label: "Build crew"),
        };
        await browser.SubmitAsync($"/Tickets/Admin/Sales/Edit/{world.Cast.Id(TicketScenes.ThisYear)}", "#ticketingSettingsForm",
        [
            .. rules.SelectMany((rule, i) => new (string, string)[]
            {
                (Field(i, "GrantProgramId"), world.Cast.Id(KeyOf(rule.Plan)).ToString()),
                (Field(i, "Kind"), rule.Kind.ToString()),
                (Field(i, "Amount"), rule.Euros),
                (Field(i, "Label"), rule.Label),
            }),
        ]);

        static string Field(int row, string name) => string.Create(CultureInfo.InvariantCulture, $"PriceRules[{row}].{name}");
    }

    /// <summary>One card is in a name the app doesn't know, until they hold up the right one. The other is too old.</summary>
    private static async Task ShowCardsAsync(World world)
    {
        await ShowCardAsync(world, "ice-baby", age: 23, isTheirName: false);
        await ShowCardAsync(world, "ice-baby", age: 23, isTheirName: true);
        await ShowCardAsync(world, NamedPeople.LongName, age: 31, isTheirName: true);
    }

    private static async Task ShowCardAsync(World world, string who, int age, bool isTheirName)
    {
        var browser = await world.BrowseAsync(world.Cast[who]);
        var check = await browser.SubmitAsync("/Tickets/Buy", "form[action$='/YoungAdult/Start']");
        await browser.SubmitAsync(check.Location.PathName, "form[action*='/Didit/Fake/']",
            ("birthDate", LocalDatePattern.Iso.Format(world.Today.PlusYears(-age).PlusDays(-100))),
            ("nameMatches", isTheirName ? "true" : "false"),
            ("status", nameof(DiditStatus.Approved)));
    }

    private static string DayOf(World world, int? day) => day is { } known ? LocalDatePattern.Iso.Format(world.Gate.PlusDays(known)) : "";

    private static string UrlOf(World world, EntitlementPlan plan) => $"/Grants/Admin/{world.Cast.Id(KeyOf(plan))}";

    private static string KeyOf(EntitlementPlan plan) => $"entitlement:{plan.Name}";
}
