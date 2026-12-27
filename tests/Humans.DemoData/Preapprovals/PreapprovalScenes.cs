using System.Globalization;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Finance.Contracts;
using Humans.Preapprovals.Domain;
using Humans.Preapprovals.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Preapprovals;

/// <summary>
/// The association promises people money before they spend it. The treasurer opens a pot, its managers decide who gets
/// something, and people claim it as an expense.
/// </summary>
internal static class PreapprovalScenes
{
    /// <summary>The app reminds people every night. Only these nights have something to say.</summary>
    private static readonly int[] Nights = [-344, -333, -126, -115, -78];

    public static readonly IReadOnlyList<Scene> All =
    [
        .. PreapprovalPlans.All.SelectMany(Told),
        .. Nights.Select(day => new Scene(day, "People are reminded of what they were promised", world => world.RunJobAsync("preapprovals-reminders")) { Time = new LocalTime(2, 0) }),
    ];

    private static IEnumerable<Scene> Told(PotPlan pot)
    {
        yield return new Scene(pot.Day, "Money is set aside for promises", world => OpenAsync(world, pot));
        if (pot.ClosedOn is { } closed)
            yield return new Scene(closed, "A pot for promises closes", world => CloseAsync(world, pot));

        foreach (var given in pot.Promises.Where(p => p.Asking is null).GroupBy(p => p.Day))
            yield return new Scene(given.Key, "People are promised money", world => GiveAsync(world, pot, [.. given])) { Time = new LocalTime(17, 0) };
        foreach (var promise in pot.Promises.Where(p => p.Asking is not null))
        {
            yield return new Scene(promise.Day, "People ask for money beforehand", world => AskAsync(world, pot, promise, promise.Asking!)) { Time = new LocalTime(19, 0) };
            if (promise.OnSecondThought is { } better)
                yield return new Scene(promise.Day + 1, "Somebody asks better", world => AskAsync(world, pot, promise, better)) { Time = new LocalTime(9, 0) };
            if (promise.Outcome is not Outcome.Asked)
                yield return new Scene(promise.Day + 3, "Managers answer", world => AnswerAsync(world, pot, promise)) { Time = new LocalTime(17, 0) };
        }

        foreach (var promise in pot.Promises.Where(p => p.ChangedOn != 0))
            yield return new Scene(promise.ChangedOn, "A promise changes", world => ChangeAsync(world, pot, promise)) { Time = new LocalTime(17, 0) };
    }

    private static async Task OpenAsync(World world, PotPlan pot)
    {
        var treasurer = world.Cast[NamedPeople.Treasurer];
        var accounts = await world.AsAsync(treasurer, services => services.GetRequiredService<IFinanceService>().ListExpenseAccountsAsync(activeOnly: true));
        var browser = await world.BrowseAsync(treasurer);
        var page = await browser.SubmitAsync("/Preapprovals/Admin/New", "form[action$='/Preapprovals/Admin/New']",
        [
            ("Name", pot.Name),
            ("Description", pot.Description),
            ("Kind", (pot.PerPerson is null ? ProgramKind.PerGrantAmount : ProgramKind.FixedPerPerson).ToString()),
            ("PerPersonAmount", Number(pot.PerPerson)),
            ("TotalCeiling", Number(pot.Ceiling)),
            ("HoldedAccountNumber", accounts.Single(a => string.Equals(a.Label, pot.Account, StringComparison.Ordinal)).AccountNum.ToString(CultureInfo.InvariantCulture)),
            ("ClaimBy", LocalDatePattern.Iso.Format(world.Gate.PlusDays(pot.ClaimBy))),
            ("AcceptsApplications", pot.TakesApplications ? "true" : "false"),
            .. pot.Managers.Select((who, i) => (string.Create(CultureInfo.InvariantCulture, $"ManagerUserIds[{i}]"), world.Cast[who].Id.ToString())),
        ]);
        // It goes on to the new program's own page.
        world.Cast.Add(KeyOf(pot), Guid.Parse(page.Location.PathName.Split('/')[^1]));
    }

    private static async Task CloseAsync(World world, PotPlan pot)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Treasurer]);
        await browser.SubmitAsync($"{UrlOf(world, pot)}/Edit", "form[action$='/Edit']", ("Status", nameof(ProgramStatus.Closed)));
    }

    /// <summary>Where everybody gets the same, the page takes several people and one label for all.</summary>
    private static async Task GiveAsync(World world, PotPlan pot, IReadOnlyList<PromisePlan> promises)
    {
        var browser = await world.BrowseAsync(world.Cast[ManagerOf(pot)]);
        if (pot.PerPerson is not null)
        {
            await browser.SubmitAsync(UrlOf(world, pot), "form[action$='/IssueMany']",
            [
                ("label", promises is [var only] ? only.For : ""),
                .. promises.Select((p, i) => (string.Create(CultureInfo.InvariantCulture, $"userIds[{i}]"), world.Cast[p.Who].Id.ToString())),
            ]);
        }
        else
        {
            var promise = promises.Single();
            await browser.SubmitAsync(UrlOf(world, pot), "form[action$='/Issue']",
                ("userId", world.Cast[promise.Who].Id.ToString()), ("label", promise.For), ("amount", Number(promise.Granted)));
        }

        foreach (var promise in promises)
            await RememberAsync(world, pot, promise);
    }

    private static async Task AskAsync(World world, PotPlan pot, PromisePlan promise, string words)
    {
        var browser = await world.BrowseAsync(world.Cast[promise.Who]);
        await browser.SubmitAsync($"/Preapprovals/{world.Cast.Id(KeyOf(pot))}", "form[action$='/Apply']",
            [("Form.Note", words), .. promise.Asked is { } amount ? [("Form.RequestedAmount", Number(amount))] : Array.Empty<(string, string)>()]);
        if (string.Equals(words, promise.Asking, StringComparison.Ordinal))
            await RememberAsync(world, pot, promise);
    }

    private static Task AnswerAsync(World world, PotPlan pot, PromisePlan promise) => promise.Outcome is Outcome.Declined
        ? DecideAsync(world, pot, promise, "Decline", ("note", promise.Reason!))
        : DecideAsync(world, pot, promise, "Approve", promise.Granted is { } amount ? [("amount", Number(amount))] : []);

    private static Task ChangeAsync(World world, PotPlan pot, PromisePlan promise) => promise.Outcome is Outcome.Revoked
        ? DecideAsync(world, pot, promise, "Revoke", ("reason", promise.Reason!))
        : DecideAsync(world, pot, promise, "Amount", ("amount", Number(promise.ChangedTo)));

    private static async Task DecideAsync(World world, PotPlan pot, PromisePlan promise, string what, params (string, string)[] values)
    {
        var browser = await world.BrowseAsync(world.Cast[ManagerOf(pot)]);
        await browser.SubmitAsync(UrlOf(world, pot), $"form[action$='/{world.Cast.Id(PreapprovalPlans.KeyOf(pot, promise))}/{what}']", values);
    }

    private static async Task RememberAsync(World world, PotPlan pot, PromisePlan promise)
    {
        var program = await world.AsAsync(world.Cast[NamedPeople.Treasurer], services =>
            services.GetRequiredService<IPreapprovalManagement>().GetProgramAsync(world.Cast.Id(KeyOf(pot))));
        world.Cast.Add(PreapprovalPlans.KeyOf(pot, promise), program!.Grants.Single(g => g.BeneficiaryUserId == world.Cast[promise.Who].Id).Id);
    }

    private static string ManagerOf(PotPlan pot) => pot.Managers is [var first, ..] ? first : NamedPeople.Treasurer;

    private static string UrlOf(World world, PotPlan pot) => $"/Preapprovals/Admin/{world.Cast.Id(KeyOf(pot))}";

    private static string KeyOf(PotPlan pot) => $"pot:{pot.Name}";

    private static string Number(decimal? amount) => amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
}
