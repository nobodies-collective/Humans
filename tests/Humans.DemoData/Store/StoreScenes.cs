using System.Globalization;
using AngleSharp.Html.Dom;
using Humans.DemoData.Barrios;
using Humans.DemoData.Events;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Store.Controllers;
using Humans.Store.Data;
using Humans.Store.Domain;
using Humans.Store.Services;
using Humans.Store.Services.Dtos;
using Humans.Stripe.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;
using StoreService = Humans.Store.Services.Service;

namespace Humans.DemoData.Store;

/// <summary>
/// Barrios and teams order water, power and containers for two events. After last year's, deposits went back, invoices
/// went out and Holded got the money on its books, though not every time.
/// </summary>
internal static class StoreScenes
{
    /// <summary>Holded's bank lines are found this many days after a barrio sent the money.</summary>
    private const int BankDelay = 1;

    /// <summary>After the price went up and before the event: later on, the deposit would pay for it.</summary>
    private const int DebtLetGo = -412;

    private const int DepositsBack = -352;
    private const int Refunds = -349;
    private const int Invoices = -341;

    /// <summary>What a barrio would have had to pay if the bank hadn't kept some.</summary>
    private const decimal KeptByTheBank = 4m;

    private const string Orders = "Barrios order what they need";
    private const string TeamOrders = "Teams order what they need";

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-478, "Last year's store opens", async world =>
        {
            await world.AsAsync(world.Cast[NamedPeople.StoreAdmin], async services => Accepted(await services.GetRequiredService<CatalogService>()
                .SaveSettingsAsync(new StoreSettingsDto(PretendHolded.StoreTill.Id, SimplifiedInvoiceThresholdEur: 400m))));
            foreach (var product in StorePlans.Products)
            {
                if (product.LastYear is { } then)
                    await OfferAsync(world, EventScenes.LastYear, product with { Price = then.Price, Deposit = then.Deposit });
            }
        }),
        .. StorePlans.LastYear.SelectMany(order => Told(order, EventScenes.LastYear)),
        new(-425, "A price goes up", world => RaiseAsync(world, EventScenes.LastYear, StorePlans.MuchPower, 215m)),
        new(-380, "The store's admin deletes an empty order", async world =>
        {
            var id = IdOf(world, StorePlans.LastYear.Single(o => o.Who is StorePlans.Leaving), EventScenes.LastYear);
            await SendAsync(world, NamedPeople.StoreAdmin, id, $"form[action='/Store/Order/{id}/Delete']");
        }),

        .. StorePlans.LastYear.Where(o => o is { IsTeam: false, Lines.Length: > 0 }).SelectMany(Settling),
        new(Refunds + 1, "A slow refund arrives, and the app doesn't hear of it", world => world.Outside<PretendStripe>().WriteAsync(books =>
            books.Movements.Single(m => m.IsOnItsWay && m.Account is PretendStripe.Store).IsOnItsWay = false)),
        new(-332, "Teams pay for what they used", world => BookTeamsAsync(world, world.LastGate.Year)),

        new(-112, "This year's store opens", async world =>
        {
            foreach (var product in StorePlans.Products)
                await OfferAsync(world, EventScenes.ThisYear, product);
        }),
        .. StorePlans.ThisYear.SelectMany(order => Told(order, EventScenes.ThisYear)),
        new(-98, "A price goes up", world => RaiseAsync(world, EventScenes.ThisYear, StorePlans.Container, 290m)),
        new(-92, "Something is taken off the list", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.StoreAdmin]);
            await browser.SubmitAsync("/Store/Admin/Catalog", $"form[action*='/Deactivate/{world.Cast.Id(ProductKey(EventScenes.ThisYear, StorePlans.HalfContainer))}']");
        }),
        new(-86, "A barrio that isn't coming gets its order emptied", async world =>
        {
            var id = IdOf(world, Withdrawn, EventScenes.ThisYear);
            foreach (var line in (await OrderAsync(world, id)).Lines)
                await RemoveAsync(world, NamedPeople.StoreAdmin, id, line);
        }),
        new(-80, "Teams pay for what they used", world => BookTeamsAsync(world, world.Gate.Year)),
        // Its bank hasn't taken the money yet.
        new(-73, "Barrios get money back", world => RefundAsync(world, Withdrawn, EventScenes.ThisYear, isOnItsWay: true)) { Time = new LocalTime(17, 0) },
    ];

    private static OrderPlan Withdrawn => StorePlans.ThisYear.Single(o => o.Who is StorePlans.Leaving);

    private static IEnumerable<Scene> Told(OrderPlan order, string atEvent)
    {
        yield return new(order.Day, order.IsTeam ? TeamOrders : Orders, world => PlaceAsync(world, order, atEvent)) { Time = new LocalTime(20, 0).PlusMinutes(-order.Day * 17 % 90) };
        foreach (var paid in order.Paid)
        {
            foreach (var scene in Paid(order, atEvent, paid))
                yield return scene;
        }

        if (order.Changed is { } change)
            yield return new(change.Day, "A barrio changes its order", world => ChangeAsync(world, order, atEvent, change.Product, change.Count));
    }

    private static IEnumerable<Scene> Paid(OrderPlan order, string atEvent, PaymentPlan paid)
    {
        const string card = "Barrios pay by card";
        const string debit = "Barrios pay from their bank account";
        Scene On(int days, string name, Func<World, Task> play) => new(paid.Day + days, name, play) { Time = new LocalTime(17, 30).PlusMinutes(-paid.Day * 23 % 120) };

        async Task HearOfItAsync(World world, string what, Action<StripeBooks, StripeBooks.PayPage>? first = null)
        {
            var page = await PageAsync(world, order, atEvent);
            if (first is not null)
                await world.Outside<PretendStripe>().WriteAsync(books => first(books, page));
            await HearAsync(world, page, what);
        }

        switch (paid.How)
        {
            case Paying.Card or Paying.NobodyHeard:
                return
                [
                    On(0, card, async world =>
                    {
                        var page = await OpenPageAsync(world, order, atEvent, paid.Amount);
                        await world.Outside<PretendStripe>().WriteAsync(books => books.Complete(page, world.Now, PayerOf(world, order).Name));
                        if (paid.How is Paying.Card)
                            await HearAsync(world, page, "checkout.session.completed");
                    }),
                ];
            case Paying.Debit or Paying.DebitReturned:
                return
                [
                    On(0, debit, async world =>
                    {
                        await OpenPageAsync(world, order, atEvent, paid.Amount);
                        await HearOfItAsync(world, "checkout.session.completed", (books, page) => books.Complete(page, world.Now, PayerOf(world, order).Name, isBankDebit: true));
                    }),
                    paid.How is Paying.Debit
                        ? On(5, debit, world => HearOfItAsync(world, "checkout.session.async_payment_succeeded", (books, page) => books.Collect(page, world.Now, PayerOf(world, order).Name)))
                        : On(4, "A barrio's bank sends the money back", world => HearOfItAsync(world, "checkout.session.async_payment_failed")),
                ];
            case Paying.GaveUp:
                return
                [
                    On(0, card, world => OpenPageAsync(world, order, atEvent, paid.Amount)),
                    On(1, "A barrio never finishes paying", world => HearOfItAsync(world, "checkout.session.expired", (_, page) => page.Status = "expired")),
                ];
            case Paying.Deciding:
                return [On(0, card, world => OpenPageAsync(world, order, atEvent, paid.Amount))];
            case Paying.Bank:
                return [On(BankDelay, "Barrios pay the bank", world => TransferAsync(world, order, atEvent, paid.Amount))];
            default:
                throw new NotSupportedException($"{paid.How}");
        }
    }

    /// <summary>After last year's event: the deposit, the money, the invoice.</summary>
    private static IEnumerable<Scene> Settling(OrderPlan order, int i)
    {
        const string year = EventScenes.LastYear;
        // One after the other: money that moves in the same second is hard to tell apart in Holded.
        var time = new LocalTime(10, 0).PlusMinutes(i * 9);
        yield return new(DepositsBack, "Barrios get their deposits back", world => ReturnDepositsAsync(world, order)) { Time = time };
        if (order.Ending is not Ending.DepositsBack)
            yield return new(Refunds, "Barrios get money back", world => RefundAsync(world, order, year, isOnItsWay: order.Who is StorePlans.SlowRefund)) { Time = time };
        if (order.LetGo is { } reason)
        {
            yield return new(DebtLetGo, "The treasurer lets a small debt go", async world => await SendAsync(world, NamedPeople.Treasurer, IdOf(world, order, year),
                "form:has(#writeOffReason)", ("notes", reason)));
        }

        if (order.Ending is Ending.Invoiced or Ending.Interrupted)
            yield return new(Invoices + i % 3 * 3, "Barrios get their invoices", world => InvoiceAsync(world, order)) { Time = time };
    }

    private static async Task OfferAsync(World world, string atEvent, ProductPlan product)
    {
        var gate = atEvent is EventScenes.LastYear ? world.LastGate : world.Gate;
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.StoreAdmin]);
        await browser.SubmitAsync("/Store/Admin/Catalog/Edit", "form[action$='/Catalog/Save']",
            ("EventSettingsId", $"{world.Cast.Id(atEvent)}"), ("Name", product.Name), ("Description", product.About),
            ("UnitPriceEur", Text(product.Price)), ("VatRatePercent", Text(product.Vat)), ("DepositAmountEur", product.Deposit is { } deposit ? Text(deposit) : ""),
            ("OrderableUntil", LocalDatePattern.Iso.Format(gate.PlusDays(product.Until))),
            ("HoldedRevenueAccountNum", Account(product.Books?.Income)), ("HoldedExpenseAccountNum", Account(product.Books?.Cost)),
            ("HoldedTransferAccountNum", Account(product.Books?.Used)));

        var saved = await world.AsVisitorAsync(services => services.GetRequiredService<CatalogService>()
            .GetAllProductsForEventAsync(new StoreEventKey(world.Cast.Id(atEvent), gate.Year)));
        world.Cast.Add(ProductKey(atEvent, product.Key), saved.Single(p => string.Equals(p.Name, product.Name, StringComparison.Ordinal)).Id);
    }

    private static async Task RaiseAsync(World world, string atEvent, string product, decimal price)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.StoreAdmin]);
        await browser.SubmitAsync($"/Store/Admin/Catalog/Edit/{world.Cast.Id(ProductKey(atEvent, product))}", "form[action$='/Catalog/Save']", ("UnitPriceEur", Text(price)));
    }

    private static async Task PlaceAsync(World world, OrderPlan order, string atEvent)
    {
        var browser = await world.BrowseAsync(PayerOf(world, order));
        var form = order.IsTeam
            ? $"form[action$='/Team/{world.Cast.Id(order.Who)}/Create']"
            : $"form[action$='/Order/Create/{(await BarrioScenes.SeasonAsync(world, BarrioPlans.Of(order.Who), atEvent)).Id}']";
        var page = await browser.SubmitAsync("/Store", form);
        var id = Guid.Parse(page.Url.AsSpan(page.Url.LastIndexOf('/') + 1));
        world.Cast.Add(KeyOf(order, atEvent), id);

        foreach (var (product, count) in order.Lines)
            await AddAsync(world, order, atEvent, product, count);
        if (order.Buyer is { } buyer)
        {
            await browser.SubmitAsync($"/Store/Order/{id}", "form[action$='/UpdateCounterparty']", ("Name", buyer.Name), ("VatId", buyer.TaxId),
                ("Address", buyer.Address), ("CountryCode", buyer.Country), ("Email", BarrioPlans.Of(order.Who).Email));
        }
    }

    private static async Task AddAsync(World world, OrderPlan order, string atEvent, string product, int count)
    {
        var browser = await world.BrowseAsync(PayerOf(world, order));
        await browser.SubmitAsync($"/Store/Order/{IdOf(world, order, atEvent)}", "form[action$='/AddLine']",
            ("productId", $"{world.Cast.Id(ProductKey(atEvent, product))}"), ("qty", Text(count)));
    }

    private static async Task ChangeAsync(World world, OrderPlan order, string atEvent, string product, int count)
    {
        var id = IdOf(world, order, atEvent);
        var line = (await OrderAsync(world, id)).Lines.Single(l => l.ProductId == world.Cast.Id(ProductKey(atEvent, product)));
        await RemoveAsync(world, BarrioPlans.Of(order.Who).Lead, id, line);
        if (count > 0)
            await AddAsync(world, order, atEvent, product, count);
    }

    private static Task RemoveAsync(World world, string who, Guid order, OrderLineDto line) =>
        SendAsync(world, who, order, $"form[action$='/RemoveLine']:has([value='{line.Id}'])");

    /// <summary>The barrio's lead presses Pay and is on Stripe's page.</summary>
    private static async Task<StripeBooks.PayPage> OpenPageAsync(World world, OrderPlan order, string atEvent, decimal? amount)
    {
        var id = IdOf(world, order, atEvent);
        var browser = await world.BrowseAsync(PayerOf(world, order));
        await browser.SubmitAsync($"/Store/Order/{id}", "form[action$='/Pay']", ("amountEur", Text(amount ?? (await OrderAsync(world, id)).BalanceEur)));
        world.MoveTo(world.Now + Duration.FromMinutes(3));
        return await PageAsync(world, order, atEvent);
    }

    private static Task<StripeBooks.PayPage> PageAsync(World world, OrderPlan order, string atEvent)
    {
        var id = IdOf(world, order, atEvent);
        return world.Outside<PretendStripe>().ReadAsync(books => books.PayPages.Last(p => p.Order == id));
    }

    private static async Task HearAsync(World world, StripeBooks.PayPage page, string what)
    {
        var (body, signature) = PretendStripe.Tell(page, what);
        await world.AsAppAsync(nameof(StoreStripeWebhookController), async services =>
        {
            var heard = services.GetRequiredService<IStripeService>().ParseStoreCheckoutEvent(body, signature)
                ?? throw new InvalidOperationException($"The app did not believe Stripe about {what}.");
            await services.GetRequiredService<StoreService>().HandleStripeCheckoutWebhookEventAsync(heard);
        });
    }

    /// <summary>The treasurer finds the money on the bank's list and writes it on the order.</summary>
    private static async Task TransferAsync(World world, OrderPlan order, string atEvent, decimal? amount)
    {
        var id = IdOf(world, order, atEvent);
        var known = await OrderAsync(world, id);
        var sent = amount ?? known.BalanceEur;
        var isShort = order.Who is StorePlans.ShortTransfer;
        var line = await world.Outside<PretendHolded>().WriteAsync(books => books.Statement(PretendHolded.Bank, world.Today.PlusDays(-BankDelay),
            isShort ? sent - KeptByTheBank : sent, $"TRANSF. {known.CounterpartyName!.ToUpperInvariant()}"));
        await RecordAsync(world, id, PaymentMethod.BankTransfer, sent, line);
    }

    private static Task RecordAsync(World world, Guid order, PaymentMethod how, decimal amount, HoldedBooks.BankLine line) => SendAsync(
        world, NamedPeople.Treasurer, order, "form:has(#recordMethod)", ("method", $"{how}"), ("amountEur", Text(amount)),
        ("valueDate", LocalDatePattern.Iso.Format(line.Date)), ("externalRef", line.Id));

    private static async Task ReturnDepositsAsync(World world, OrderPlan order)
    {
        var id = IdOf(world, order, EventScenes.LastYear);
        foreach (var line in (await OrderAsync(world, id)).Lines)
        {
            var product = StorePlans.Products.Single(p => string.Equals(p.Name, line.ProductName, StringComparison.Ordinal));
            var back = (line.Qty - order.Lost.Where(l => string.Equals(l.Product, product.Key, StringComparison.Ordinal)).Sum(l => l.Count)) * (line.EffectiveDeposit ?? 0);
            if (back > 0)
            {
                await SendAsync(world, NamedPeople.StoreAdmin, id, "form:has(#recordMethod)", ("method", nameof(PaymentMethod.DepositReturn)),
                    ("productId", $"{line.ProductId}"), ("amountEur", Text(back)));
            }
        }
    }

    /// <summary>The treasurer sends back what is too much, the way it came, and the order gets to know.</summary>
    private static async Task RefundAsync(World world, OrderPlan order, string atEvent, bool isOnItsWay = false)
    {
        var id = IdOf(world, order, atEvent);
        var known = await OrderAsync(world, id);
        var owed = -known.BalanceEur;
        if (owed <= 0)
            return;

        var intents = known.Payments.Select(p => p.StripePaymentIntentId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (intents.Count == 0)
        {
            var line = await world.Outside<PretendHolded>().WriteAsync(books =>
                books.Statement(PretendHolded.Bank, world.Today, -owed, $"TRANSF. DEVOLUCION {known.CounterpartyName!.ToUpperInvariant()}"));
            await RecordAsync(world, id, PaymentMethod.Refund, owed, line);
            return;
        }

        await world.Outside<PretendStripe>().WriteAsync(books =>
        {
            var paid = books.Movements.Where(m => m.Type is "charge" && m.Intent is { } intent && intents.Contains(intent)).MaxBy(m => m.Amount)!;
            World.Require(paid.Amount >= owed * 100, $"{order.Who} never paid as much as it should get back.");
            books.Refund(paid, world.Now, (long)(owed * 100), $"{paid.Text}, money back", isOnItsWay);
        });
        await SendAsync(world, NamedPeople.Treasurer, id, "form[action$='/CheckStripeRefunds']");
    }

    /// <summary>The app sends it to Holded and books the money there right away.</summary>
    private static async Task InvoiceAsync(World world, OrderPlan order)
    {
        await StripeFeed.CatchUpAsync(world);
        var holded = world.Outside<PretendHolded>();
        holded.IsMatchingDown = order.Ending is Ending.Interrupted;
        await SendAsync(world, NamedPeople.StoreAdmin, IdOf(world, order, EventScenes.LastYear), "form[action$='/IssueInvoice']");
        holded.IsMatchingDown = false;
    }

    /// <summary>Moves the cost to the budget of the team that ordered, for the months that are over.</summary>
    private static Task BookTeamsAsync(World world, int year) => world.AsAsync(world.Cast[NamedPeople.StoreAdmin], async services =>
    {
        var (lines, refused) = await services.GetRequiredService<StoreTransferBooking>().BookAsync(year);
        World.Require(refused is null && lines.All(l => l.Outcome is TransferOutcome.Posted), $"The teams' orders were not booked: {refused ?? lines.FirstOrDefault(l => l.Error is not null)?.Error}");
    });

    private static async Task<IHtmlDocument> SendAsync(World world, string who, Guid order, string form, params (string, string)[] values) =>
        await (await world.BrowseAsync(world.Cast[who])).SubmitAsync($"/Store/Order/{order}", form, values);

    private static Task<OrderDto> OrderAsync(World world, Guid id) => world.AsVisitorAsync(async services =>
        await services.GetRequiredService<StoreService>().GetOrderAsync(id) ?? throw new InvalidOperationException($"The store has no order {id}."));

    /// <summary>The barrio's lead or the team's coordinator. The teams admin orders for a team that has none yet.</summary>
    private static Person PayerOf(World world, OrderPlan order)
    {
        if (!order.IsTeam)
            return BarrioScenes.LeadOf(world, BarrioPlans.Of(order.Who));
        var team = TeamPlans.Of(order.Who);
        return world.Cast[TeamScenes.LeadDay(team) < order.Day ? team.Leads[0] : NamedPeople.TeamsAdmin];
    }

    private static Guid IdOf(World world, OrderPlan order, string atEvent) => world.Cast.Id(KeyOf(order, atEvent));

    private static string KeyOf(OrderPlan order, string atEvent) => $"store-order:{atEvent}:{order.Who}";

    private static string ProductKey(string atEvent, string product) => $"product:{atEvent}:{product}";

    private static string Text(decimal number) => number.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Account(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static void Accepted(AdminMutationResult result) => World.Require(result.Succeeded, $"The store refused: {result.Refusal}");
}
