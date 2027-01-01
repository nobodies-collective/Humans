using System.Net;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Store;
using Humans.DemoData.Telling;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Humans.Holded.Services;
using Humans.Pleo.Services;
using Humans.Stripe.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Finance;

/// <summary>
/// The money seen from the app: every night it copies what Holded, Stripe and Pleo say, and the treasurer sorts out
/// where they don't agree. The bookkeeper works in Holded only, about once a month.
/// </summary>
internal static class FinanceScenes
{
    private const int Today = -70;

    /// <summary>The first evening with the books, and how many days until the next one.</summary>
    private const int Books = -784;
    private const int Pace = 28;
    private const int LastBooks = Today - 2;

    private static readonly LocalTime Night = new(3, 0);
    private static readonly LocalTime Evening = new(19, 0);

    private static readonly int[] BookDays = [.. Enumerable.Range(0, (LastBooks - Books) / Pace + 1).Select(i => Books + i * Pace), LastBooks];

    /// <summary>In the real app every night. Here after the bookkeeper worked, and more often towards the end.</summary>
    private static readonly int[] Nights = [.. BookDays.Select(d => d + 1)
        .Concat(Enumerable.Range(0, 9).Select(week => -140 + week * 7)).Concat(Enumerable.Range(Today - 8, 9)).Distinct().Order()];

    public static readonly IReadOnlyList<Scene> All =
    [
        .. BookDays.Select(day => new Scene(day, "The bookkeeper catches up", WriteBooksAsync) { Time = Evening }),
        .. Nights.Select(day => new Scene(day, "The app copies Holded, Stripe and Pleo", ImportAsync) { Time = Night }),

        new(-770, "Budget lines get an account in Holded", world => ProvisionAsync(world, 62900100, left: 0)),
        new(-768, "The treasurer picks accounts for costs outside the budget", world => AsTreasurerAsync<IFinanceWrite>(world, finance =>
            finance.CreateOrLinkExpenseAccountAsync("Asesores", BookkeepingPlans.Advisers))),
        new(-595, "Budget lines get an account in Holded", world => ProvisionAsync(world, 62900200, left: 0)),
        new(-275, "Budget lines get an account in Holded", world => ProvisionAsync(world, 62900300, left: 1)),
        new(-425, "The treasurer picks accounts for the cards", AddCardAccountsAsync),
        new(-448, "The treasurer picks accounts for costs outside the budget", world => AddAccountsAsync(world, "Low income travel support")),
        new(-300, "The treasurer tells the app which card account is which", LinkStripeAsync),
        new(-272, "The treasurer picks accounts for costs outside the budget", AddThisYearsAccountsAsync),

        // Not the last time: some are still waiting.
        .. BookDays[..^1].Where(day => day > CardSpending.TopUps[0].Day).Select(day =>
            new Scene(day + 1, "Card payments go into the books", BookCardsAsync) { Time = new LocalTime(16, 0) }),
        new(-298, "The treasurer sorts the Pleo categories", SortCategoriesAsync),
        new(-82, "The treasurer adds this year's card categories", AddThisYearsCardCategoriesAsync) { Time = new LocalTime(17, 0) },
        new(-119, "The treasurer rebuilds the copy of the books while the nightly one starts", RebuildLateAsync) { Time = new LocalTime(2, 59) },
        new(-74, "Holded doesn't answer about a card payment", LoseAnswerAsync) { Time = new LocalTime(16, 0) },

        new(-96, "The treasurer writes down what is left to do", AddTodosAsync),
        new(-75, "The treasurer crosses something off", FinishTodoAsync),
        new(LastBooks, "The treasurer checks how much Holded is asked", world => AsTreasurerAsync<IHoldedAdminService>(world, async holded =>
            World.Require(await holded.RefreshUsageAsync(), "Holded didn't say."))),
        new(LastBooks, "Somebody else touches the books", SpoilBooksAsync) { Time = new LocalTime(20, 0) },
        new(Today - 1, "The bank starts saying what is in the account", SayBankBalanceAsync) { Time = new LocalTime(12, 0) },
        new(Today, "The ice stand's key to Stripe runs out", LoseKeyAsync) { Time = new LocalTime(8, 0) },
    ];

    private static async Task WriteBooksAsync(World world)
    {
        await CardSales.CatchUpAsync(world);
        await Bookkeeper.CatchUpAsync(world);
    }

    private static async Task ImportAsync(World world)
    {
        await CardSales.CatchUpAsync(world);
        await StripeFeed.CatchUpAsync(world);
        await CardSpending.CatchUpAsync(world);
        foreach (var job in new[] { "holded-sync", "pleo-sync", "expense-recon", "stripe-mirror-sync", "finance-creditor-link-check", "sepa-bank-booking" })
            await world.RunJobAsync(job);
    }

    /// <summary>One at a time, as the page offers, until <paramref name="left"/> categories have none.</summary>
    private static Task ProvisionAsync(World world, int block, int left) => AsTreasurerAsync<IFinanceAdminService>(world, async finance =>
    {
        var plan = await finance.GetProvisioningPlanAsync(block);
        for (var open = plan.Rows.Count(r => r.State is "ToAdd"); open > left; open--)
            await finance.ProvisionAsync(block, addAll: false);
    });

    private static Task AddCardAccountsAsync(World world) => AsTreasurerAsync<IFinanceWrite>(world, async finance =>
    {
        foreach (var (number, name) in BookkeepingPlans.Chart.Where(a => a.Name.StartsWith("Dept - ", StringComparison.Ordinal)))
            await finance.CreateOrLinkExpenseAccountAsync(name, number);
    });

    private static async Task AddThisYearsAccountsAsync(World world)
    {
        await AddAccountsAsync(world, "Art grants", "Workshop materials", "Workgroups / Welcome guide");
        await AsTreasurerAsync<IFinanceWrite>(world, async finance =>
        {
            var old = await finance.CreateOrLinkExpenseAccountAsync("Old workshop rent", existingAccountNum: null);
            await finance.SetExpenseAccountActiveAsync(old.AccountNum, isActive: false);
        });
    }

    private static Task AddAccountsAsync(World world, params string[] names) => AsTreasurerAsync<IFinanceWrite>(world, async finance =>
    {
        foreach (var name in names)
            await finance.CreateOrLinkExpenseAccountAsync(name, existingAccountNum: null);
    });

    private static Task LinkStripeAsync(World world) => AsTreasurerAsync<FinanceOverviewService>(world, async finance =>
        Accepted(await finance.SaveStripeLinksAsync(BookkeepingPlans.Tills.ToDictionary(t => t.Account, string? (t) => t.Stripe))));

    private static Task BookCardsAsync(World world) => AsTreasurerAsync<PleoBooking>(world, async cards =>
    {
        if ((await cards.GetSettingsAsync()).ContactId is null)
        {
            var contact = await world.Outside<PretendHolded>().ReadAsync(books => books.Contacts.Single(c => c.Name is BookkeepingPlans.CardShops).Id);
            await cards.SaveSettingsAsync(contact, PretendHolded.Cards.Id);
        }

        foreach (var kind in new[] { PleoRunKind.Book, PleoRunKind.Receipts, PleoRunKind.Corrections })
            await cards.RunAsync(kind, limit: null, CancellationToken.None);
    });

    /// <summary>One copies the books at a time, so the nightly one gives way.</summary>
    private static Task RebuildLateAsync(World world)
    {
        world.Outside<PretendHolded>().Meanwhile = () => world.RunJobAsync("holded-sync");
        return AsTreasurerAsync<IHoldedService>(world, holded => holded.SyncLedgerAsync(full: true));
    }

    /// <summary>It may have landed or not, so the app never sends that one again.</summary>
    private static async Task LoseAnswerAsync(World world)
    {
        var holded = world.Outside<PretendHolded>();
        holded.BillTrouble = (HttpStatusCode.ServiceUnavailable, "Service unavailable");
        await AsTreasurerAsync<PleoBooking>(world, cards => cards.RunAsync(PleoRunKind.Book, limit: 1, CancellationToken.None));
        holded.BillTrouble = null;
    }

    private static Task SortCategoriesAsync(World world) => AsTreasurerAsync<IPleoAdminService>(world, async pleo =>
    {
        var treasurer = world.Cast[NamedPeople.Treasurer].Id;
        Accepted(await pleo.AddCategoryAsync("Bank fees", "62600000", treasurer));
        var known = (await pleo.GetCategoriesPageAsync()).Categories.Single(c => c.Name is "Dept - LNT");
        Accepted(await pleo.LinkCategoryAsync(CardSpending.CleaningUp, known.Id, treasurer));
    });

    private static async Task AddThisYearsCardCategoriesAsync(World world)
    {
        string[] names = [CardSpending.PowerThisYear, CardSpending.InfrastructureThisYear];
        // The newest of that name: every year's budget has its own accounts.
        var accounts = await world.Outside<PretendHolded>().ReadAsync(books => names
            .Select(name => (Name: name, Number: books.Chart.Where(a => string.Equals(a.Name, name, StringComparison.Ordinal)).Max(a => a.Number)))
            .ToList());
        await world.Outside<PretendPleo>().WriteAsync(cards =>
        {
            foreach (var (name, number) in accounts)
                cards.Sort(name, number, name);
        });
    }

    private static Task AddTodosAsync(World world) => AsTreasurerAsync<FinanceTodoService>(world, async todo =>
    {
        Accepted(await todo.AddManualItemAsync("Get the deposit back for the generator hire", 450m));
        Accepted(await todo.AddManualItemAsync("Ask Rótulos La Pajarita for a corrected invoice, wrong tax number", 296.45m));
        Accepted(await todo.AddManualItemAsync("Add the new board members to the bank account", amount: null));
        Accepted(await todo.AddManualItemAsync("Find the receipt for the coffee with the town council", 23.60m));
    });

    private static Task FinishTodoAsync(World world) => AsTreasurerAsync<FinanceTodoService>(world, async todo =>
    {
        var items = (await todo.GetAsync()).ManualItems;
        World.Require(await todo.MarkManualItemDoneAsync(items.First(i => i.Text.StartsWith("Find", StringComparison.Ordinal)).Id), "The app has no such item.");
    });

    /// <summary>What the app works out from the lines, less a charge the feed never delivered.</summary>
    private static async Task SayBankBalanceAsync(World world)
    {
        var worked = 0m;
        await AsTreasurerAsync<FinanceTodoService>(world, async todo =>
            worked = (await todo.GetAsync()).Cash!.Rows.Single(r => r.AccountNum == PretendHolded.Bank.Account).Really!.Value);
        await world.Outside<PretendHolded>().WriteAsync(books => books.SayBalance(PretendHolded.Bank, worked - 36.30m));
    }

    /// <summary>What a night's import should notice: things nobody has confirmed, explained or finished.</summary>
    private static async Task SpoilBooksAsync(World world)
    {
        var (half, twice) = await world.Outside<PretendPleo>().ReadAsync(cards => (CardOf(cards, "Two shovels and a pickaxe"), CardOf(cards, "Fuel, second visit")));
        await world.Outside<PretendHolded>().WriteAsync(books =>
        {
            var day = world.Today;
            books.Move(day.PlusDays(-2), BookkeepingPlans.Rent, PretendHolded.Bank.Account, 121m, "Alquiler de nave, revisar").IsUnconfirmed = true;
            books.Statement(PretendHolded.Bank, day.PlusDays(-5), 120m, "TRANSF. M OLIVARES DEVOLUCION");
            books.Statement(PretendHolded.Bank, day.PlusDays(-4), -183.40m, "TRANSF. FERRETERIA CASA JULIAN");
            books.Statement(PretendHolded.Bank, day.PlusDays(-3), -64.13m, "ADEUDO SEGUROS ALMENARA");
            // One bill, taken twice by the bank: nobody can say which paid it.
            books.Statement(PretendHolded.Bank, day.PlusDays(-6), -116.16m, "RECIBO AGUAS SIERRA BAJA");
            books.Statement(PretendHolded.Bank, day.PlusDays(-2), -116.16m, "RECIBO AGUAS SIERRA BAJA");
            foreach (var entry in books.Journal.Where(e => e.Date.Year < day.Year))
                entry.IsChecked = true;

            books.Move(day.PlusDays(-3), BookkeepingPlans.BankFees, PretendHolded.Cards.Account, 14.90m, "Cargo sin identificar");
            var shops = books.Contacts.Single(c => c.Name is BookkeepingPlans.CardShops);
            books.Draft(shops, day.PlusDays(-7), "Ferretería Casa Julián", $"Pleo-{half}", [new HoldedBooks.BillRow("Ferretería Casa Julián", 118.60m, 62900112)]);
            books.Draft(shops, day.PlusDays(-1), "Gasolinera La Cruz", $"Pleo-{twice}", [new HoldedBooks.BillRow("Gasolinera La Cruz", 59.77m, 62900118)]);
        });

        static string CardOf(PleoBooks cards, string note) => cards.Entries.Single(e => string.Equals(e.Note, note, StringComparison.Ordinal)).Id;
    }

    private static async Task LoseKeyAsync(World world)
    {
        await world.Outside<PretendStripe>().WriteAsync(books => { books.IsIceKeyExpired = true; });
        await AsTreasurerAsync<IStripeMirrorAdminService>(world, stripe => stripe.SyncAsync());
    }

    private static void Accepted(string? refusal) => World.Require(refusal is null, $"The app would not do it: {refusal}");

    private static Task AsTreasurerAsync<T>(World world, Func<T, Task> act) where T : notnull =>
        world.AsAsync(world.Cast[NamedPeople.Treasurer], services => act(services.GetRequiredService<T>()));
}
