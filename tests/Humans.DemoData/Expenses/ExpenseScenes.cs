using System.Globalization;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Preapprovals;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Expenses.Contracts;
using Humans.Expenses.Services;
using Humans.Finance.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Expenses;

/// <summary>
/// People claim back what they paid: they file it with their receipts, the coordinator of the budget looks at it, the
/// treasurer approves it, and the app sends it to Holded. Who is paid when is Finance's story.
/// </summary>
internal static class ExpenseScenes
{
    public static readonly IReadOnlyList<Scene> All = [.. ExpensePlans.All.SelectMany(Told)];

    /// <summary>Everything that happens to one claim.</summary>
    public static IEnumerable<Scene> Told(ExpensePlan plan)
    {
        yield return new Scene(plan.Day, "People claim what they paid", world => FileAsync(world, plan)) { Time = new LocalTime(18, 0) };
        if (plan.Fate >= Fate.SentBackByCoordinator)
            yield return new Scene(plan.Day + plan.Pace, "Coordinators look at claims", world => EndorseAsync(world, plan)) { Time = new LocalTime(20, 0) };
        if (plan.Fate >= Fate.SentBackByTreasurer)
            yield return new Scene(plan.Day + 2 * plan.Pace, "The treasurer goes through the claims", world => ApproveAsync(world, plan)) { Time = new LocalTime(plan.IsLeftWaiting ? 22 : 21, 0) };
    }

    private static async Task FileAsync(World world, ExpensePlan plan)
    {
        var filer = world.Cast[plan.IsOnBehalf ? NamedPeople.Treasurer : plan.Who];
        var browser = await world.BrowseAsync(filer);
        var page = await browser.SubmitAsync("/Expenses/New", "form[action$='/Expenses/New']", [
            ("HoldedAccountNumber", (await AccountAsync(world, plan)).ToString(CultureInfo.InvariantCulture)),
            ("Note", plan.Subject),
            .. plan.IsOnBehalf ? [("SubmitterUserId", world.Cast[plan.Who].Id.ToString())] : Array.Empty<(string, string)>(),
            .. PromiseOf(plan) is var (pot, promise) ? [("PreapprovalGrantId", world.Cast.Id(PreapprovalPlans.KeyOf(pot, promise)).ToString())] : Array.Empty<(string, string)>(),
        ]);
        // It goes on to the new claim's own page, /Expenses/{id}/Edit.
        var id = Guid.Parse(page.Location.PathName.Split('/')[2]);
        world.Cast.Add(KeyOf(plan), id);

        await AttachAsync(world, filer, id, plan);
        if (plan.Fate is Fate.Draft)
            return;

        if (plan.Spent.FirstOrDefault(s => s.WithoutReceipt is not null) is { } bare)
        {
            var treasurer = await world.BrowseAsync(world.Cast[NamedPeople.Treasurer]);
            await treasurer.SubmitAsync($"/Expenses/{id}/Lines/New?type={ExpenseLineType.NoReceipt}", "form[action$='/Lines/AddNoReceipt']",
                ("Description", bare.What), ("Amount", Number(bare.Amount)), ("Reason", bare.WithoutReceipt!));
        }

        if (IsFirst(plan))
            await browser.SubmitAsync($"/Expenses/{id}/Iban", "form[action$='/Iban']", ("Iban", ExpensePlans.Ibans[plan.Who]));
        await browser.SubmitAsync($"/Expenses/{id}", "form[action$='/Submit']");
        if (plan.Fate is Fate.Withdrawn)
            await browser.SubmitAsync($"/Expenses/{id}", "form[action$='/Withdraw']");
    }

    private static Task AttachAsync(World world, Person filer, Guid report, ExpensePlan plan) => world.AsAsync(filer, async services =>
    {
        var expenses = services.GetRequiredService<IExpenseReportManagement>();
        foreach (var (spent, number) in plan.Spent.Where(s => s.WithoutReceipt is null).Select((s, i) => (s, i)))
        {
            var line = await AddAsync(expenses, report, spent.What, spent.Amount, spent.Paid is null ? ExpenseLineType.Receipt : ExpenseLineType.Invoice, parent: null,
                spent.Shop is null ? null : Receipt(world, spent.Shop, spent.What, spent.Amount, isInvoice: spent.Paid is not null, number: -plan.Day + number));
            foreach (var (what, amount) in spent.Paid ?? [])
                await AddAsync(expenses, report, what, amount, ExpenseLineType.Receipt, line, Receipt(world, spent.Shop!, what, amount, isInvoice: false, number: 1));
        }
    });

    private static async Task<Guid> AddAsync(IExpenseReportManagement expenses, Guid report, string what, decimal amount, ExpenseLineType type, Guid? parent, ExpenseFileUpload? file)
    {
        var added = await expenses.AddLineAsync(report, what, amount, type, parent, file);
        World.Require(added.Succeeded, $"The app would not add {what}: {added.Error}");
        return added.LineId!.Value;
    }

    /// <summary>One in three people takes a photo.</summary>
    private static ExpenseFileUpload Receipt(World world, string shop, string what, decimal amount, bool isInvoice, int number) => number % 3 == 0 && !isInvoice
        ? new ExpenseFileUpload($"IMG_{1000 + number}.jpg", "image/jpeg", new MemoryStream(PaperReceipt.Photograph(number)))
        : new ExpenseFileUpload(isInvoice ? "factura.pdf" : "ticket.pdf", "application/pdf",
            new MemoryStream(PaperReceipt.Print(shop, world.Today.PlusDays(-3), [(what, amount)], isInvoice ? "FACTURA" : "FACTURA SIMPLIFICADA")));

    private static async Task EndorseAsync(World world, ExpensePlan plan)
    {
        var url = $"/Expenses/{world.Cast.Id(KeyOf(plan))}";
        var reviewer = ReviewerOf(plan);
        var browser = await world.BrowseAsync(world.Cast[reviewer]);
        if (plan.Fate is Fate.SentBackByCoordinator)
        {
            await browser.SubmitAsync(url, "form[action$='Reject']", ("Reason", plan.Reason!));
            return;
        }

        foreach (var spent in plan.Spent.Where(s => s.IsDeclined))
        {
            var row = (await browser.OpenAsync(url)).QuerySelectorAll("form[action$='/Decline']").Single(f => f.Closest("tr")!.TextContent.Contains(spent.What, StringComparison.Ordinal));
            await browser.SubmitAsync(url, $"form[action='{row.GetAttribute("action")}']", ("Reason", plan.Reason!));
        }

        await browser.SubmitAsync(url, "form[action$='/Endorse']", ("MaxAmount", plan.EndorsedUpTo is { } cap ? Number(cap) : ""));
    }

    private static async Task ApproveAsync(World world, ExpensePlan plan)
    {
        var url = $"/Expenses/{world.Cast.Id(KeyOf(plan))}";
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Treasurer]);
        if (plan.Fate is Fate.SentBackByTreasurer)
        {
            await browser.SubmitAsync(url, "form[action$='/Reject']", ("Reason", plan.Reason!));
            return;
        }

        await browser.SubmitAsync(url, "form[action$='/Approve']", plan.ApprovedUpTo is { } cap ? [("MaxAmount", Number(cap))] : []);
        if (plan.IsLeftWaiting)
            return;

        var holded = world.Outside<PretendHolded>();
        holded.BillTrouble = plan.Trouble;
        await world.RunJobAsync("expenses-holded-outbox");
        holded.BillTrouble = null;
    }

    /// <summary>
    /// The manager of the pot, or the team's coordinator once it has one. What is nobody's goes to the treasurer.
    /// </summary>
    private static string ReviewerOf(ExpensePlan plan) =>
        PromiseOf(plan) is var (pot, _) ? pot.Managers[0]
        : TeamPlans.All.SingleOrDefault(t => string.Equals(t.Name, plan.For, StringComparison.Ordinal)) is { Leads: [var lead, ..] } team
        && TeamScenes.LeadDay(team) < plan.Day + plan.Pace
            ? lead
            : NamedPeople.Treasurer;

    private static async Task<int> AccountAsync(World world, ExpensePlan plan)
    {
        var accounts = await world.AsAsync(world.Cast[plan.Who], services => services.GetRequiredService<IFinanceService>().ListExpenseAccountsAsync(activeOnly: true));
        return accounts.Single(a => string.Equals(a.Label, plan.For, StringComparison.Ordinal) || a.Label.EndsWith($" / {plan.For}", StringComparison.Ordinal)).AccountNum;
    }

    /// <summary>The first claim they send in, for which the app wants to know where the money goes.</summary>
    private static bool IsFirst(ExpensePlan plan) =>
        ExpensePlans.All.Where(p => string.Equals(p.Who, plan.Who, StringComparison.Ordinal) && p.Fate is not Fate.Draft).MinBy(p => p.Day) == plan;

    private static (PotPlan Pot, PromisePlan Promise)? PromiseOf(ExpensePlan plan)
    {
        if (plan.Promise is not var (name, what))
            return null;
        var pot = PreapprovalPlans.All.Single(p => string.Equals(p.Name, name, StringComparison.Ordinal));
        return (pot, pot.Promises.Single(p => string.Equals(p.For, what, StringComparison.Ordinal)));
    }

    private static string KeyOf(ExpensePlan plan) => $"expense:{plan.Subject}";

    private static string Number(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
