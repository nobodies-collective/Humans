using AngleSharp.Dom;
using Humans.DemoData.Events;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services;
using Humans.Tickets.Services.Checkout;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Tickets;

/// <summary>
/// Two ticket sales. Last year's is over; this year's is two months in, and everything that can happen to a ticket has
/// happened to one: refunds, a new name, a companion, resale, and a shop whose books don't agree.
/// </summary>
internal static class TicketScenes
{
    private const string LastYear = "sale:last-year";
    public const string ThisYear = "sale:this-year";

    private static readonly LocalTime Offering = new(11, 30);

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-560, "Last year's ticket sale opens", world => OpenSaleAsync(world, LastYear, NamedPeople.FormerOrganiser, new TicketingSettingsSave(
            Id: null, world.Cast.Id(EventScenes.LastYear), PretendTicketShop.ShopKey, PlatformEventRef: null, TicketSalesMode.Open,
            SalesCloseAt: null, Capacity: 350, TicketVatRate: 0.10m,
            [
                Wave("Early bird", world.LastGate.PlusDays(-115), 10000),
                Wave("General sale", world.LastGate.PlusDays(-35), 12000),
                Wave("Last call", world.LastGate, 15000),
            ],
            VipTotalsMinor: [], PriceRules: []))),
        .. Buying(LastYear, TicketPlans.LastYear, "People buy last year's tickets"),
        new(-364, "Last year's ticket sale closes", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
            await browser.SubmitAsync($"/Tickets/Admin/Sales/Edit/{world.Cast.Id(LastYear)}", "#ticketingSettingsForm", ("Mode", nameof(TicketSalesMode.Closed)));
        }),

        new(TicketPlans.Opened, "This year's ticket sale opens", world => OpenSaleAsync(world, ThisYear, NamedPeople.TicketsAdmin, new TicketingSettingsSave(
            Id: null, world.Cast.Id(EventScenes.ThisYear), PretendTicketShop.ShopKey, PlatformEventRef: null, TicketSalesMode.Open,
            SalesCloseAt: world.At(0, LocalTime.Midnight), Capacity: 400, TicketVatRate: 0.10m,
            [
                Wave("Early bird", world.Gate.PlusDays(TicketPlans.EarlyBirdEnds), 12000),
                Wave("General sale", world.Gate.PlusDays(-30), 15000),
                Wave("Last call", world.Gate, 18000),
            ],
            VipTotalsMinor: [30000, 50000], PriceRules: [])
        {
            ChildTypes =
            [
                new TicketChildType { Name = TicketPlans.SmallChild, UnderAge = 5, PriceMinor = 0 },
                new TicketChildType { Name = TicketPlans.BigChild, UnderAge = 14, PriceMinor = 4500 },
            ],
            DonationPurposes = [TicketPlans.ArtGrants, TicketPlans.LowIncome, TicketPlans.Restoration],
        })) { Time = new LocalTime(8, 0) },
        .. Buying(ThisYear, TicketPlans.Ordinary, "People buy tickets"),
        .. Buying(ThisYear, TicketPlans.Special, "People buy tickets"),
        // Every five minutes in the real app. Here only after an order that never got paid.
        .. TicketPlans.Special.Where(p => p.How is Payment.None or Payment.PaidTooLate or Payment.DebitReturned && p.On < -70)
            .Select(plan => new Scene(plan.On, "Orders that nobody paid lapse", world => world.RunJobAsync("tickets-checkout-reconcile")) { Time = new LocalTime(13, 0) }),
        new(-90, "Somebody changes their mind before paying", CallOffAsync) { Time = new LocalTime(9, 40) },

        .. Enumerable.Range(TicketPlans.Opened + 1, -70 - TicketPlans.Opened).Select(day => new Scene(day, "The app guesses how many will come",
            world => world.RunJobAsync("tickets-forecast")) { Time = new LocalTime(4, 20) }),
        .. new[] { -120, -98, -84, -72 }.Select(day => new Scene(day, "Ticket holders are asked to help out",
            world => world.RunJobAsync("tickets-join-invitations")) { Time = new LocalTime(11, 0) }),

        .. TeamHelps(),
        .. Companions(),
        .. Resale(),

        new(-78, "Two people say they aren't coming", async world =>
        {
            foreach (var role in TicketPlans.Friends[^2..])
            {
                var person = world.Cast[role];
                await world.AsAsync(person, async services => World.Require(
                    await services.GetRequiredService<IEventParticipationManagement>().DeclareNotAttendingAsync(person.Id, world.Cast.Id(EventScenes.ThisYear)),
                    $"{person.Name} could not say they aren't coming."));
            }
        }),
    ];

    private static IEnumerable<Scene> TeamHelps()
    {
        const string name = "The ticket team helps people out";
        return
        [
            new(-86, name, world => RefundAsync(world, "part-refund", 3000, "Arrived two days late, agreed with the ticket team")) { Time = new LocalTime(16, 0) },
            new(-80, name, world => RefundAsync(world, "refund-declined", 15000, "Cannot come after all", isDeclined: true)),
            new(-73, name, world => RefundAsync(world, "refund-on-its-way", 15000, "Bought twice by mistake")),
            new(-74, name, world => RefundAsync(world, "refund-by-hand", 15000, "Cannot come after all")),
            new(-79, name, world => OnTicketAsync(world, "refunded", "Void", ("reason", "Moved abroad and asked for the money back"))),
            new(-78, name, world => OnTicketAsync(world, "voided", "Void", ("noRefund", "true"), ("reason", "Asked not to attend by the safety team"))),
            new(-77, name, world => OnTicketAsync(world, "restored", "Void", ("noRefund", "true"), ("reason", "Reported as a double booking"))),
            new(-76, name, world => OnTicketAsync(world, "restored", "Restore", ("reason", "It was another order; this one is right"))),
            new(-75, name, world => RenameAsync(world, "moved", TicketPlans.Friends[3], "Broke a leg; a friend comes instead")),
            new(-75, name, world => RenameAsync(world, "name-corrected", BuyerOf("name-corrected"), "Second surname was missing", " Soler")),
        ];
    }

    private static IEnumerable<Scene> Companions()
    {
        const string name = "Some need a companion";
        return
        [
            new(-79, name, world => OnTicketAsync(world, "companion-by-team", "Companion",
                ("holderName", "Robin Vale"), ("reason", "Personal assistant, no account in Humans"))),
            new(-76, name, world => AskForCompanionAsync(world, "companion-approved", TicketPlans.Friends[4])),
            new(-76, name, world => AskForCompanionAsync(world, "companion-declined", TicketPlans.Friends[5])),
            new(-76, name, world => AskForCompanionAsync(world, "companion-withdrawn", TicketPlans.Friends[6])),
            new(-75, name, world => OnMineAsync(world, "companion-withdrawn", "/Companion/Withdraw")),
            new(-74, name, world => AnswerCompanionAsync(world, "companion-approved", isYes: true, note: "")),
            new(-74, name, world => AnswerCompanionAsync(world, "companion-declined", isYes: false,
                "Companion tickets are for people who need support on site. Your friend can buy a ticket.")),
            new(-72, name, world => AskForCompanionAsync(world, "companion-asked", TicketPlans.Friends[7])),
        ];
    }

    /// <summary>Each ticket is sold on the afternoon it is offered, except the last three, which are still waiting.</summary>
    private static IEnumerable<Scene> Resale()
    {
        const string name = "Tickets are sold on";
        return
        [
            new(TicketPlans.ResaleOpened, "Resale opens", async world =>
            {
                var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
                await browser.SubmitAsync($"/Tickets/Admin/Sales/{world.Cast.Id(ThisYear)}/Resale", "form[action$='/Resale/Open']");
            }),
            .. Enumerable.Range(TicketPlans.ResaleOpened + 1, -71 - TicketPlans.ResaleOpened).Select(day => new Scene(day,
                "Sellers get their money back", world => world.RunJobAsync("tickets-resale-refund-batch")) { Time = new LocalTime(21, 0) }),

            new(-81, name, world => OnMineAsync(world, "seller", "/Offer")) { Time = Offering },
            new(-79, name, world => OnMineAsync(world, "seller-held-back", "/Offer")) { Time = Offering },
            new(-79, name, world => RefundAsync(world, "buys-by-mistake", 15000, "Bought by mistake")) { Time = new LocalTime(17, 0) },
            new(-77, name, world => OfferToAsync(world, "seller-to-a-friend", BuyerOf("buys-from-a-friend"))) { Time = Offering },
            new(-76, name, world => OnMineAsync(world, "seller-changes-mind", "/Offer")) { Time = Offering },
            new(-76, name, world => OnMineAsync(world, "seller-changes-mind", "/Withdraw")) { Time = new LocalTime(14, 0) },
            new(-75, name, world => OnMineAsync(world, "seller-taken-out", "/Offer")) { Time = Offering },
            new(-75, name, async world =>
            {
                var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
                await browser.SubmitAsync($"/Tickets/Admin/Sales/{world.Cast.Id(ThisYear)}/Resale", "form[action*='/Resale/'][action$='/Withdraw']",
                    ("reason", "The holder wrote in: they are coming after all"));
            }) { Time = new LocalTime(14, 0) },
            new(-71, name, world => OnMineAsync(world, "seller-not-paid-yet", "/Offer")) { Time = Offering },
            new(-71, name, world => OnMineAsync(world, "seller-waiting", "/Offer")) { Time = new LocalTime(17, 0) },
            new(-71, name, world => OfferToAsync(world, "seller-waiting-for-a-friend", TicketPlans.Friends[8])) { Time = new LocalTime(17, 30) },
            new(-71, name, world => OnMineAsync(world, "seller-waiting-with-a-child", "/Offer")) { Time = new LocalTime(18, 0) },
        ];
    }

    /// <summary>Everybody else buys in the morning, before anyone offers a ticket that day.</summary>
    private static IEnumerable<Scene> Buying(string sale, IEnumerable<TicketPlan> plans, string name) =>
        plans.Select((plan, i) => new Scene(plan.On, name, world => BuyAsync(world, sale, plan))
        {
            Time = new LocalTime(plan.Hour, 0).PlusMinutes(i * 13 % 55),
        });

    private static async Task OpenSaleAsync(World world, string sale, string admin, TicketingSettingsSave settings)
    {
        await world.AsAsync(world.Cast[admin], async services => Accepted(
            (await services.GetRequiredService<ITicketCheckoutService>().SaveTicketingSettingsAsync(settings)).Refusal, "open the ticket sale"));

        var browser = await world.BrowseAsync(world.Cast[admin]);
        var link = (await browser.OpenAsync("/Tickets/Admin/Sales")).QuerySelectorAll("a[href*='/Sales/Edit/']")
            .Select(a => Guid.Parse(a.GetAttribute("href")!.Split('/')[^1])).Single(id => !world.Cast.IsKnown(id));
        world.Cast.Add(sale, link);
    }

    /// <summary>The buyer pays, or doesn't, and comes back to their order a few minutes later.</summary>
    private static async Task BuyAsync(World world, string sale, TicketPlan plan)
    {
        var buyer = world.Cast[plan.Buyer];
        var id = await world.AsAsync(buyer, async services =>
        {
            services.GetRequiredService<PretendTicketShop>().Next = plan.How;
            var started = await services.GetRequiredService<ITicketCheckoutService>().StartCheckoutAsync(
                new StartCheckout(world.Cast.Id(sale), plan.ForSelf, plan.VipTotal, plan.Donation, plan.Purpose,
                    new Uri("http://localhost/Tickets/Buy/Order/"), PeopleScenes.Of(plan.Buyer).Language)
                {
                    Children = [.. plan.Children.Select(c => new ChildEntry(c.Name, c.Kind))],
                    OtherEmails = [.. plan.Others.Select(other => world.Cast[other].Email)],
                }, buyer.Id);
            return started.OrderId
                ?? throw new InvalidOperationException($"{buyer.Name} could not buy {plan.Key}: {started.Refusal} {started.RefusalArgument}");
        });
        world.Cast.Add(plan.Key, id);

        world.MoveTo(world.Now + Duration.FromMinutes(4));
        await world.AsAsync(buyer, services => services.GetRequiredService<ITicketCheckoutService>().GetBuyOrderAsync(id));
    }

    private static Task CallOffAsync(World world)
    {
        var buyer = world.Cast[BuyerOf("called-off")];
        return world.AsAsync(buyer, async services => Accepted(
            (await services.GetRequiredService<ITicketCheckoutService>().CancelAsync(OrderOf(world, "called-off"), buyer.Id)).Refusal, "cancel the order"));
    }

    private static Task RefundAsync(World world, string order, long amount, string reason, bool isDeclined = false) =>
        world.AsAsync(world.Cast[NamedPeople.TicketsAdmin], async services =>
        {
            var result = await services.GetRequiredService<ITicketCheckoutService>().RefundAsync(OrderOf(world, order), amount, reason, Guid.NewGuid());
            World.Require(result.Succeeded != isDeclined, $"The refund of {order} went differently: {result.Refusal}");
        });

    /// <summary>Sends one of the forms on the ticket team's page about the first ticket of <paramref name="order"/>.</summary>
    private static async Task OnTicketAsync(World world, string order, string form, params (string, string)[] values)
    {
        // Only an admin may bring a voided ticket back.
        var browser = await world.BrowseAsync(world.Cast[form is "Restore" ? NamedPeople.Founder : NamedPeople.TicketsAdmin]);
        var page = await browser.OpenAsync($"/Tickets/Admin/Sales/Order/{OrderOf(world, order)}");
        var ticket = page.QuerySelector("a[href*='/Ticket/']")?.GetAttribute("href")
            ?? throw new InvalidOperationException($"There is no ticket on {order}.");
        await browser.SubmitAsync(ticket, $"form[action$='/{form}']", values);
    }

    private static Task RenameAsync(World world, string order, string holder, string reason, string more = "")
    {
        var person = PeopleScenes.Of(holder);
        return OnTicketAsync(world, order, "Rename", ("holderName", $"{person.First} {person.Last}{more}"), ("holderEmail", person.Email), ("reason", reason));
    }

    /// <summary>Sends one of the forms on "my tickets", as the buyer of <paramref name="order"/>.</summary>
    private static async Task OnMineAsync(World world, string order, string form, params (string, string)[] values)
    {
        var browser = await world.BrowseAsync(world.Cast[BuyerOf(order)]);
        await browser.SubmitAsync("/Tickets/Buy/Mine", $"form[action$='{form}']", values);
    }

    private static async Task OfferToAsync(World world, string order, string friend)
    {
        await OnMineAsync(world, order, "/Offer");
        await OnMineAsync(world, order, "/Invite", ("inviteeEmail", world.Cast[friend].Email));
        await world.KeepLinkAsync($"mail:{order}", world.Cast[friend].Email, "/Tickets/Buy/Resale/");
    }

    private static Task AskForCompanionAsync(World world, string order, string companion) => OnMineAsync(world, order, "/Companion",
        ("companionEmail", world.Cast[companion].Email), ("note", "I use a wheelchair and need a hand on uneven ground."));

    private static async Task AnswerCompanionAsync(World world, string order, bool isYes, string note)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
        var url = $"/Tickets/Admin/Sales/{world.Cast.Id(ThisYear)}/Companions";
        var page = await browser.OpenAsync(url);
        var form = page.QuerySelectorAll("form[action*='/Companions/']").Single(f => About(f, OrderOf(world, order))).GetAttribute("action");
        await browser.SubmitAsync(url, $"form[action='{form}']", ("approve", isYes ? "true" : "false"), ("note", note));
    }

    /// <summary>The request links to the order it is about.</summary>
    private static bool About(IElement form, Guid order) =>
        form.Closest(".list-group-item")?.QuerySelector($"a[href*='/Order/{order}/']") is not null;

    private static string BuyerOf(string order) => TicketPlans.Special.Single(p => string.Equals(p.Key, KeyOf(order), StringComparison.Ordinal)).Buyer;

    private static Guid OrderOf(World world, string order) => world.Cast.Id(KeyOf(order));

    private static string KeyOf(string order) => $"order:{order}";

    private static TicketSalesWave Wave(string name, LocalDate endsOn, long price) => new() { Name = name, EndsOn = endsOn, PriceMinor = price };

    private static void Accepted(string? refusal, string what) => World.Require(refusal is null, $"The app would not {what}: {refusal}");
}
