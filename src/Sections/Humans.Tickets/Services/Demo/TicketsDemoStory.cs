using Humans.Base.Configuration;
using Humans.Base.Demo;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Users.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Tickets.Services.Demo;

/// <summary>
/// A month of ticket sales for the active event on the <see cref="DemoTicketingPlatform"/>: every order, ticket, refund,
/// companion request and resale state, orders the platform disagrees about, and two people who are not coming. Settings'
/// demo events, where they exist, show the other ways an event can sell. An event that already sells tickets keeps
/// its settings and gets no demo sales.
/// </summary>
/// <remarks>
/// Not made: the "Stuck" badges, which only show a fault the reconcile job clears within five minutes. The unpaid order
/// lapses after an hour, as any does, so a later top-up opens a new one.
/// </remarks>
internal sealed class TicketsDemoStory(
    DemoCheckout demo,
    DemoTicketingPlatform platform,
    IEventParticipationManagement participations,
    ITicketService tickets,
    ISettingsService settings,
    IUserService users,
    IOptions<EmailSettings> emailSettings,
    IClock clock) : IDemoStory
{
    private const string SettingsPrefix = "tickets:settings:";
    private const string OrderPrefix = "tickets:order:";
    private const string ResaleOpenPrefix = "tickets:resale-open:";
    private const string NotComingPrefix = "tickets:not-coming:";

    /// <summary>Settings' demo events, by its story's keys: absent until that story makes them.</summary>
    private const string EventPrefix = "settings:event:";

    public DemoStoryKey Key => new("tickets");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, new("grants")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var evt = settings.GetActiveEventSettings();
        if (evt is null)
        {
            world.Report("tickets: no active event, so nothing was sold. Create one in Settings, then top up.");
            return;
        }

        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var programs = await world.MadeAsync("grants:program:", ct);
        var program = programs.TryGetValue($"grants:program:{evt.Id:N}", out var made) ? made : (Guid?)null;
        if (await EnsureSettingsAsync(world, evt, TicketSalesMode.Open, program, ct) is { } settingsId)
        {
            var sale = new Telling(demo, platform, users, world, crowd, settingsId, BaseUri, SalesEnd(evt), ct);
            // Everyone buys before anyone resells: a ticket waiting in resale would be sold to the next buyer.
            await sale.SellFreshTicketsAsync();
            await sale.ChangeTicketsAsync();
            await sale.AskForCompanionsAsync();
            await sale.SellToDisagreeAboutAsync();
            await sale.OpenResaleAsync();
            await sale.ResellAsync();
            await sale.LeaveUnpaidAsync();
        }

        foreach (var number in new[] { 66, 67 })
            if (crowd.TryGetValue(DemoCast.HumanKey(number), out var userId))
                await world.EnsureAsync($"{NotComingPrefix}{evt.Id:N}:{number}",
                    (_, _) => Task.FromResult(true),
                    async (_, token) =>
                    {
                        await participations.DeclareNotAttendingAsync(userId, evt.Id, token);
                        return userId;
                    }, ct);

        await SellOtherEventsAsync(world, crowd, evt.Id, program, ct);
    }

    /// <summary>The last day of the month told about: today, or a month before the gate once the event is over.</summary>
    private Instant SalesEnd(EventSettingsInfo evt)
    {
        var now = clock.GetCurrentInstant();
        var gate = evt.GateOpeningDate.AtStartOfDayInZone(evt.TimeZone).ToInstant();
        return gate > now ? now : gate - Duration.FromDays(30);
    }

    private Uri BaseUri => new(emailSettings.Value.BaseUrl);

    /// <summary>
    /// The event's ticketing settings on the demo platform, or null when the event sells some other way. A new
    /// generation takes over what the last one left on the same event, since an event has one set of settings.
    /// </summary>
    private async Task<Guid?> EnsureSettingsAsync(
        IDemoWorld world, EventSettingsInfo evt, TicketSalesMode mode, Guid? program, CancellationToken ct)
    {
        var existing = (await demo.Checkout.ListTicketingSettingsAsync(ct)).FirstOrDefault(s => s.EventSettingsId == evt.Id);
        if (existing is not null && !IsDemo(existing))
        {
            world.Report($"tickets: {evt.EventName} already sells through {existing.PlatformKey}, so the demo sold nothing there.");
            return null;
        }

        var id = await world.EnsureAsync($"{SettingsPrefix}{evt.Id:N}",
            async (id, token) => await demo.Checkout.GetTicketingSettingsAsync(id, token) is not null,
            async (_, token) =>
            {
                if (existing?.CancelledAt is null)
                {
                    // Opened before the first sale, which is also where the reconciliation starts.
                    demo.Clock.Now = SalesEnd(evt) - Duration.FromDays(35);
                    Require(await demo.Checkout.SaveTicketingSettingsAsync(
                        NewSettings(evt, existing?.Id, mode, program), world.ActorUserId, token), $"ticketing settings for {evt.EventName}");
                }
                return (await demo.Checkout.ListTicketingSettingsAsync(token)).Single(s => s.EventSettingsId == evt.Id).Id;
            }, ct);
        if (existing?.CancelledAt is null)
            return id;
        // The story cancels one event itself, which is not news on a later run.
        if (!(await world.MadeAsync(StoppedKey(id), ct)).ContainsKey(StoppedKey(id)))
            world.Report($"tickets: {evt.EventName} is cancelled, so the demo sold nothing more there.");
        return null;
    }

    private static string StoppedKey(Guid settingsId) => $"{ResaleOpenPrefix}{settingsId:N}:stopped";

    private static bool IsDemo(TicketingSettings ticketing) =>
        string.Equals(ticketing.PlatformKey, DemoTicketingPlatform.PlatformKey, StringComparison.Ordinal);

    private TicketingSettingsSave NewSettings(EventSettingsInfo evt, Guid? id, TicketSalesMode mode, Guid? program)
    {
        var today = SalesEnd(evt).InZone(evt.TimeZone).Date;
        var gate = evt.GateOpeningDate;
        IReadOnlyList<TicketPriceRule> rules = program is not { } programId ? []
            : mode == TicketSalesMode.InvitedOnly
                ? [new TicketPriceRule { GrantProgramId = programId, Kind = TicketPriceRuleKind.EarlyAccess, AmountMinor = 2000, Label = "Early bird crew" }]
                :
                [
                    new TicketPriceRule { GrantProgramId = programId, Kind = TicketPriceRuleKind.ClassPrice, AmountMinor = 9000, Label = "Demo crew" },
                    new TicketPriceRule { GrantProgramId = programId, Kind = TicketPriceRuleKind.Discount, AmountMinor = 1000, Label = "Thank you for building" },
                ];
        return new TicketingSettingsSave(id, evt.Id, DemoTicketingPlatform.PlatformKey, PlatformEventRef: null, mode,
            SalesCloseAt: gate > today.PlusDays(1) ? gate.AtStartOfDayInZone(evt.TimeZone).ToInstant() : null,
            Capacity: 400, TicketVatRate: 0.10m,
            Waves:
            [
                new TicketSalesWave { Name = "Early bird", EndsOn = today.PlusDays(-14), PriceMinor = 12000 },
                new TicketSalesWave { Name = "General sale", EndsOn = today.PlusDays(21), PriceMinor = 15000 },
                new TicketSalesWave { Name = "Last call", EndsOn = LocalDate.Max(gate, today.PlusDays(60)), PriceMinor = 18000 },
            ],
            VipTotalsMinor: [30000, 50000], rules)
        {
            ChildTypes =
            [
                new TicketChildType { Name = "Under 5", UnderAge = 5, PriceMinor = 0 },
                new TicketChildType { Name = "5 to 13", UnderAge = 14, PriceMinor = 4500 },
            ],
            DonationPurposes = ["Art grants", "Low income tickets", "Site restoration"],
        };
    }

    /// <summary>The ways of selling the active event does not show: closed, resale only, cancelled and invited only.</summary>
    private async Task SellOtherEventsAsync(
        IDemoWorld world, IReadOnlyDictionary<string, Guid> crowd, Guid activeEventId, Guid? program, CancellationToken ct)
    {
        var events = await world.MadeAsync(EventPrefix, ct);
        foreach (var (slug, mode, buyer) in new[]
                 {
                     ("last-year", TicketSalesMode.Closed, 1),
                     ("thaw", TicketSalesMode.ResaleOnly, 71),
                     ("embers", TicketSalesMode.Closed, 81),
                     ("next-year", TicketSalesMode.InvitedOnly, 0),
                 })
        {
            if (!events.TryGetValue($"{EventPrefix}{slug}", out var eventId)
                // A tester may have switched to one of them; its sales are then told above.
                || eventId == activeEventId
                || await settings.GetEventSettingsByIdAsync(eventId, ct) is not { } evt
                // Invited only needs a grant program to say who is invited.
                || (mode == TicketSalesMode.InvitedOnly && program is null))
                continue;
            var opened = mode == TicketSalesMode.InvitedOnly ? mode : TicketSalesMode.Open;
            if (await EnsureSettingsAsync(world, evt, opened, program, ct) is not { } settingsId || buyer == 0)
                continue;
            var sale = new Telling(demo, platform, users, world, crowd, settingsId, BaseUri, SalesEnd(evt), ct);
            await sale.SellOtherEventAsync(buyer, resell: mode == TicketSalesMode.ResaleOnly);
            if (string.Equals(slug, "embers", StringComparison.Ordinal))
                await sale.CancelEventAsync();
            else
                await sale.StopFreshSalesAsync(mode);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        demo.Clock.Now = clock.GetCurrentInstant();
        var orders = await world.MadeAsync(OrderPrefix, ct);
        // Open orders first: a ticket one of them is buying from resale cannot be voided.
        foreach (var (_, id) in orders)
            if (await demo.Checkout.GetOrderDetailAsync(id, ct) is { Order: { IsOpen: true } open })
                await demo.Checkout.CancelAsync(id, open.BuyerUserId, ct);
        foreach (var (key, id) in orders)
        {
            var detail = await demo.Checkout.GetOrderDetailAsync(id, ct);
            foreach (var ticket in (detail?.Tickets ?? []).Where(t => t.ParentTicketId is null))
                // The adult's dependents go with it, and one already void or resold needs nothing.
                if ((await demo.Checkout.GetTicketAsync(ticket.Id, ct))?.IsHeld == true)
                    await demo.Checkout.VoidTicketAsync(ticket.Id, "Demo world reset", 0, world.ActorUserId, ct);
            var after = await demo.Checkout.GetOrderDetailAsync(id, ct);
            if (after?.Order.IsOpen == true)
                await world.MarkLeftBehindAsync(key, "A payment on its way cannot be cancelled.", ct);
            else if (after?.Tickets.Any(t => t.IsHeld) == true)
                await world.MarkLeftBehindAsync(key, "Its ticket is held by an order the demo did not make.", ct);
            else
                await world.MarkRetiredAsync(key, ct);
        }

        foreach (var (key, userId) in await world.MadeAsync(NotComingPrefix, ct))
        {
            var eventId = Guid.ParseExact(key.AsSpan(NotComingPrefix.Length, 32), "N");
            if ((await tickets.GetParticipationsAsync(userId, ct)).Any(p => p.EventSettingsId == eventId
                    && p is { Status: ParticipationStatus.NotAttending, Source: ParticipationSource.UserDeclared }))
                await participations.UndoNotAttendingAsync(userId, eventId, ct);
            await world.MarkRetiredAsync(key, ct);
        }

        foreach (var (key, _) in await world.MadeAsync(ResaleOpenPrefix, ct))
            await world.MarkRetiredAsync(key, ct);
        foreach (var (key, id) in await world.MadeAsync(SettingsPrefix, ct))
        {
            if (await demo.Checkout.GetTicketingSettingsAsync(id, ct) is { CancelledAt: null } ticketing && IsDemo(ticketing))
                Require(await demo.Checkout.SaveTicketingSettingsAsync(
                    Resave(ticketing, TicketSalesMode.Closed), world.ActorUserId, ct), "closed ticket sales");
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private static TicketingSettingsSave Resave(TicketingSettings s, TicketSalesMode mode) => new(
        s.Id, s.EventSettingsId, s.PlatformKey, s.PlatformEventRef, mode, s.SalesCloseAt, s.Capacity, s.TicketVatRate,
        s.Waves, s.VipTotalsMinor, s.PriceRules)
    {
        ChildTypes = s.ChildTypes,
        DonationPurposes = s.DonationPurposes ?? [],
        Switches = s.EffectiveSwitches,
        TermsFolder = s.TermsFolder,
    };

    private static void Require(CheckoutMutationResult result, string what)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Could not make demo {what}: {result.Refusal}");
    }

    /// <summary>
    /// One event's sales in one run. An order is made once, by its ledger row; each later step runs only while its
    /// entry is missing from the order's timeline, so a second run changes nothing and a tester's own change stays.
    /// </summary>
    private sealed class Telling(
        DemoCheckout demo, DemoTicketingPlatform platform, IUserService users, IDemoWorld world, IReadOnlyDictionary<string, Guid> crowd,
        Guid settingsId, Uri baseUri, Instant now, CancellationToken ct)
    {
        private ITicketSeeding Checkout => demo.Checkout;

        private Guid Actor => world.ActorUserId;

        public async Task SellFreshTicketsAsync()
        {
            await BuyAsync("early-bird", 1, 30);
            await BuyAsync("family", 2, 29, basket: c => c with
            {
                Children = [new ChildEntry("Nilo Arroyo", "Under 5"), new ChildEntry("Vera Arroyo", "5 to 13")],
            });
            await BuyAsync("friends", 3, 27, basket: c => c with { OtherEmails = [Email(10), Email(20)] });
            await BuyAsync("gift", 4, 26, DemoPayment.Debit, c => c with { ForSelf = false, OtherEmails = [Email(40)] });
            await BuyAsync("vip", 5, 25, basket: c => c with { VipTotalMinor = 30000 });
            await BuyAsync("donation-only", 6, 24, basket: c => c with { ForSelf = false, DonationMinor = 5000, DonationPurpose = "Art grants" });
            await BuyAsync("ticket-with-donation", 7, 22, basket: c => c with { DonationMinor = 2000 });
            await BuyAsync("crew-price", 11, 18);
            await BuyAsync("guest", 15, 6);
            await BuyAsync("bank-transfer", 24, 2, DemoPayment.TransferOnItsWay);

            if (await BuyAsync("abandoned", 8, 21, DemoPayment.Unpaid) is { IsOpen: true } abandoned)
                await SettleAsync(abandoned, Duration.FromHours(2));
            if (await BuyAsync("called-off", 9, 20, DemoPayment.Unpaid) is { IsOpen: true } calledOff)
            {
                demo.Clock.Now = calledOff.CreatedAt + Duration.FromMinutes(10);
                Require(await Checkout.CancelAsync(calledOff.Id, calledOff.BuyerUserId, ct), "cancelled order");
            }
            await BuyAsync("debit-returned", 16, 19, DemoPayment.DebitReturned);
            await BuyAsync("chargeback", 23, 15, DemoPayment.Disputed);
        }

        public async Task ChangeTicketsAsync()
        {
            await RefundAsync(await BuyAsync("part-refund", 17, 18), 3000, "Arrived two days late, agreed with the ticket team", 16);
            await RefundAsync(await BuyAsync("refund-declined", 19, 16, DemoPayment.RefundDeclined), 12000, "Cannot come after all", 10);
            await RefundAsync(await BuyAsync("refund-on-its-way", 21, 16, DemoPayment.Debit), 12000, "Bought twice by mistake", 3);
            await RefundAsync(await BuyAsync("refund-by-hand", 22, 15, DemoPayment.Transfer), 12000, "Cannot come after all", 4);

            if (await BuyAsync("refunded", 18, 17) is { } refunded && await AdultAsync(refunded) is { } returned)
                await OnceAsync(refunded, TicketCheckoutOrderEventKind.Voided, 9, () => Checkout.VoidTicketAsync(
                    returned.Id, "Moved abroad and asked for the money back", refunded.TicketTotalMinor, Actor, ct));
            if (await BuyAsync("voided", 36, 13) is { } voided && await AdultAsync(voided) is { } ended)
                await OnceAsync(voided, TicketCheckoutOrderEventKind.Voided, 8, () => Checkout.VoidTicketAsync(
                    ended.Id, "Asked not to attend by the safety team", 0, Actor, ct));
            if (await BuyAsync("restored", 28, 14) is { } restored && await AdultAsync(restored) is { } mistaken)
            {
                await OnceAsync(restored, TicketCheckoutOrderEventKind.Voided, 7, () => Checkout.VoidTicketAsync(
                    mistaken.Id, "Reported as a double booking", 0, Actor, ct));
                await OnceAsync(restored, TicketCheckoutOrderEventKind.Restored, 6, () => Checkout.RestoreTicketAsync(
                    mistaken.Id, "It was another order; this one is right", Actor, ct));
            }
            if (await BuyAsync("moved", 26, 14) is { } moved && await AdultAsync(moved) is { } passedOn && await PersonAsync(70) is { } next)
                await OnceAsync(moved, TicketCheckoutOrderEventKind.Renamed, 5, () => Checkout.RenameTicketAsync(
                    passedOn.Id, next.FullName, next.Email!, "Broke a leg; a friend comes instead", overrideRules: false, Actor, ct));
            if (await BuyAsync("name-corrected", 27, 14) is { } corrected && await AdultAsync(corrected) is { HolderEmail: { } address } same)
                await OnceAsync(corrected, TicketCheckoutOrderEventKind.Renamed, 5, () => Checkout.RenameTicketAsync(
                    same.Id, $"{same.HolderName} Soler", address, "Second surname was missing", overrideRules: false, Actor, ct));
        }

        public async Task AskForCompanionsAsync()
        {
            if (await BuyAsync("companion-by-team", 29, 13) is { } led && await AdultAsync(led) is { } parent)
            {
                await OnceAsync(led, TicketCheckoutOrderEventKind.CompanionIssued, 9, () => Checkout.IssueCompanionAsync(
                    parent.Id, "Robin Vale", holderEmail: null, "Personal assistant, no account in Humans", overrideCapacity: false, Actor, ct));
                await DeliverCompanionAsync(parent);
            }

            await RequestAsync("companion-asked", 32, 110, null);
            await RequestAsync("companion-approved", 31, 80, (request, _) => Checkout.DecideCompanionRequestAsync(request, true, null, Actor, ct));
            await RequestAsync("companion-declined", 33, 130, (request, _) => Checkout.DecideCompanionRequestAsync(
                request, false, "Companion tickets are for people who need support on site. Your friend can buy a ticket.", Actor, ct));
            await RequestAsync("companion-withdrawn", 34, 140, (_, ticket) => Checkout.WithdrawCompanionRequestAsync(ticket.Id, ticket.HolderUserId!.Value, ct));
        }

        /// <summary>One order for each way the platform's list can differ from Humans' own.</summary>
        public async Task SellToDisagreeAboutAsync()
        {
            await BuyAsync("recorded-elsewhere", 56, 23, DemoPayment.RecordedElsewhere);
            await BuyAsync("billed-twice", 57, 20, DemoPayment.BilledTwice);
            await BuyAsync("total-off", 58, 17, DemoPayment.TotalOff);
            await BuyAsync("refunded-there", 59, 12, DemoPayment.RefundedThere);
            await BuyAsync("disputed-there", 61, 11, DemoPayment.DisputedThere);
            await BuyAsync("ticket-count-off", 62, 9, DemoPayment.TicketCountOff);
            await BuyAsync("fee-off", 63, 8, DemoPayment.FeeOff);
            if (await BuyAsync("paid-too-late", 64, 10, DemoPayment.PaidTooLate) is { IsOpen: true } late)
                await SettleAsync(late, Duration.FromHours(2));
        }

        public Task OpenResaleAsync() => world.EnsureAsync($"{ResaleOpenPrefix}{settingsId:N}",
            (_, _) => Task.FromResult(true),
            async (_, token) =>
            {
                demo.Clock.Now = Ago(12);
                Require(await Checkout.SetResaleOpenAsync(settingsId, true, Actor, token), "resale");
                return settingsId;
            }, ct);

        /// <summary>
        /// The seller offers, then the next buyer without a class price takes the oldest offer. Told in the order it
        /// happened, since the queue decides who sells.
        /// </summary>
        public async Task ResellAsync()
        {
            var soldAndRefunded = await BuyAsync("resale-refunded", 37, 20);
            var heldBack = await BuyAsync("resale-held-back", 47, 19);
            var invited = await BuyAsync("resale-invited", 42, 18);
            var sold = await BuyAsync("resale-sold", 39, 17);
            var changedMind = await BuyAsync("resale-withdrawn", 44, 16);
            var takenOut = await BuyAsync("resale-withdrawn-by-team", 46, 16);
            var waiting = await BuyAsync("resale-waiting", 49, 14);
            var waitingInvited = await BuyAsync("resale-waiting-invited", 51, 13);
            var waitingFamily = await BuyAsync("resale-waiting-family", 53, 12, basket: c => c with
            {
                Children = [new ChildEntry("Olmo Prado", "5 to 13")],
            });

            await OfferAsync(soldAndRefunded, 11);
            await BuyAsync("resale-buyer", 38, 10);
            await OfferAsync(heldBack, 9.5);
            await RefundAsync(await BuyAsync("resale-buyer-refunded", 48, 9), 15000, "Bought by mistake", 8.8);
            await OfferAsync(invited, 8, inviting: 43);
            await BuyAsync("resale-invited-buyer", 43, 7);
            await world.EnsureAsync($"{ResaleOpenPrefix}{settingsId:N}:batch",
                (_, _) => Task.FromResult(true),
                async (_, token) =>
                {
                    demo.Clock.Now = Ago(6);
                    await Checkout.RunResaleRefundBatchAsync(settingsId, token);
                    return settingsId;
                }, ct);

            if (await OfferAsync(changedMind, 5.8) is { } kept)
                await OnceAsync(changedMind!, TicketCheckoutOrderEventKind.ResaleWithdrawn, 5.5, () => Checkout.WithdrawOfferAsync(
                    kept.Id, kept.HolderUserId!.Value, ct));
            if (await OfferAsync(takenOut, 5.8) is { } asked)
                await OnceAsync(takenOut!, TicketCheckoutOrderEventKind.ResaleWithdrawn, 5.4, async () =>
                {
                    var offer = (await Checkout.GetOffersForSettingsAsync(settingsId, ct)).Single(o => o.TicketId == asked.Id);
                    return await Checkout.WithdrawOfferForHolderAsync(offer.Id, "The holder wrote in: they are coming after all", Actor, ct);
                });

            await OfferAsync(sold, 5);
            await BuyAsync("resale-buyer-today", 41, 0.1);
            await OfferAsync(waiting, 4);
            await OfferAsync(waitingInvited, 3, inviting: 52);
            await OfferAsync(waitingFamily, 2);
        }

        /// <summary>An order still being paid, which also holds the oldest ticket in resale.</summary>
        public Task LeaveUnpaidAsync() => BuyAsync("unpaid", 54, 0.005, DemoPayment.Unpaid,
            c => c with { DonationMinor = 1000, DonationPurpose = "Low income tickets" },
            lasts: order => order.IsOpen && order.ExpiresAt > now);

        public async Task SellOtherEventAsync(int firstBuyer, bool resell)
        {
            var first = await BuyAsync("first", firstBuyer, 9);
            await BuyAsync("second", firstBuyer + 1, 8, basket: c => c with { DonationMinor = 1500 });
            if (resell)
                await OfferAsync(first, 7);
        }

        public Task StopFreshSalesAsync(TicketSalesMode mode) => ChangeSalesAsync(async (ticketing, token) =>
            await Checkout.SaveTicketingSettingsAsync(Resave(ticketing, mode), Actor, token));

        /// <summary>The reconcile job then voids the tickets and refunds the orders, as for any cancelled event.</summary>
        public Task CancelEventAsync() => ChangeSalesAsync((ticketing, token) =>
            Checkout.CancelEventAsync(ticketing.Id, "The site lost its permit after the storm", Actor, token));

        /// <summary>Once per event, so a tester may open the sale again.</summary>
        private Task ChangeSalesAsync(Func<TicketingSettings, CancellationToken, Task<CheckoutMutationResult>> change) =>
            world.EnsureAsync(StoppedKey(settingsId),
                (_, _) => Task.FromResult(true),
                async (_, token) =>
                {
                    demo.Clock.Now = Ago(1);
                    Require(await change((await Checkout.GetTicketingSettingsAsync(settingsId, token))!, token), "end of ticket sales");
                    return settingsId;
                }, ct);

        /// <summary>
        /// The order, paid and delivered as <paramref name="payment"/> says; null when the buyer is missing from the cast.
        /// <paramref name="lasts"/> is for an order that ends on its own and is then made again.
        /// </summary>
        private async Task<TicketCheckoutOrder?> BuyAsync(
            string slug, int buyer, double daysAgo, DemoPayment payment = DemoPayment.Card,
            Func<StartCheckout, StartCheckout>? basket = null, Func<TicketCheckoutOrder, bool>? lasts = null)
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(buyer), out var buyerId))
                return null;
            var id = await world.EnsureAsync($"{OrderPrefix}{settingsId:N}:{slug}",
                async (id, token) => (await Checkout.GetOrderDetailAsync(id, token))?.Order is { } order && lasts?.Invoke(order) != false,
                async (planned, token) =>
                {
                    if (await Checkout.GetOrderDetailAsync(planned, token) is not null)
                        return planned;
                    demo.Clock.Now = Ago(daysAgo);
                    platform.NextPayment = payment;
                    var command = new StartCheckout(settingsId, ForSelf: true, VipTotalMinor: null, DonationMinor: 0, DonationPurpose: null,
                        new Uri(baseUri, "/Tickets/Buy/Order/"), "en");
                    var result = await Checkout.StartCheckoutAsync(basket?.Invoke(command) ?? command, buyerId, planned, token);
                    return result.OrderId ?? throw new InvalidOperationException(
                        $"Could not make demo order {slug}: {result.Refusal} {result.RefusalArgument}");
                }, ct);
            var made = (await Checkout.GetOrderDetailAsync(id, ct))!.Order;
            // Nothing moves an unpaid order but time, and the caller says when that has passed.
            if (made.State == TicketCheckoutOrderState.Pending && payment is not (DemoPayment.Unpaid or DemoPayment.PaidTooLate))
                made = await SettleAsync(made, Duration.FromMinutes(4));
            if (made.State == TicketCheckoutOrderState.Paid)
                await DeliverAsync(made);
            return made;
        }

        /// <summary>The platform reports what became of the payment, <paramref name="later"/> than the order.</summary>
        private async Task<TicketCheckoutOrder> SettleAsync(TicketCheckoutOrder order, Duration later)
        {
            demo.Clock.Now = order.CreatedAt + later;
            await Checkout.PlatformOrderChangedAsync(DemoTicketingPlatform.PlatformKey, order.PlatformOrderId!, ct);
            return (await Checkout.GetOrderDetailAsync(order.Id, ct))!.Order;
        }

        private async Task DeliverAsync(TicketCheckoutOrder order)
        {
            if (await HappenedAsync(order.Id, TicketCheckoutOrderEventKind.TicketsEmailed))
                return;
            demo.Clock.Now = (order.PaidAt ?? order.CreatedAt) + Duration.FromMinutes(1);
            await demo.Delivery.DeliverAsync(order.Id, ct);
        }

        private async Task DeliverCompanionAsync(TicketCheckoutTicket parent)
        {
            if ((await Checkout.GetTicketsForSettingsAsync(settingsId, ct)).FirstOrDefault(t =>
                    t.ParentTicketId == parent.Id && t.Kind == TicketHolderKind.Companion) is { } companion)
                await DeliverAsync((await Checkout.GetOrderDetailAsync(companion.OrderId, ct))!.Order);
        }

        private Task RefundAsync(TicketCheckoutOrder? order, long amountMinor, string reason, double daysAgo) =>
            order is null ? Task.CompletedTask
                : OnceAsync(order, TicketCheckoutOrderEventKind.RefundRequested, daysAgo,
                    () => Checkout.RefundAsync(order.Id, amountMinor, reason, Actor, ct));

        private async Task RequestAsync(
            string slug, int holder, int companion, Func<Guid, TicketCheckoutTicket, Task<CheckoutMutationResult>>? answer)
        {
            if (await BuyAsync(slug, holder, 12) is not { } order || await AdultAsync(order) is not { HolderUserId: { } holderId } ticket)
                return;
            await OnceAsync(order, TicketCheckoutOrderEventKind.CompanionRequested, 4, () => Checkout.RequestCompanionAsync(
                ticket.Id, holderId, Email(companion), "I use a wheelchair and need a hand on uneven ground.", ct));
            if (answer is null)
                return;
            await OnceAsync(order, TicketCheckoutOrderEventKind.CompanionRequestDecided, 3, async () =>
            {
                var request = (await Checkout.GetCompanionRequestsAsync(settingsId, ct)).First(r => r.Request.TicketId == ticket.Id);
                return await answer(request.Request.Id, ticket);
            });
            await DeliverCompanionAsync(ticket);
        }

        /// <summary>The holder's ticket once it is up for resale, with a link sent to <paramref name="inviting"/>.</summary>
        private async Task<TicketCheckoutTicket?> OfferAsync(TicketCheckoutOrder? order, double daysAgo, int? inviting = null)
        {
            if (order is null || await AdultAsync(order) is not { HolderUserId: { } holderId } ticket)
                return null;
            await OnceAsync(order, TicketCheckoutOrderEventKind.ResaleOffered, daysAgo, () => Checkout.OfferForResaleAsync(ticket.Id, holderId, ct));
            if (inviting is { } friend)
                await OnceAsync(order, TicketCheckoutOrderEventKind.ResaleInvited, daysAgo, () => Checkout.InviteBuyersAsync(
                    ticket.Id, holderId, [Email(friend)], new Uri(baseUri, "/Tickets/Buy/Resale/"), "en", ct));
            return ticket;
        }

        private async Task OnceAsync(
            TicketCheckoutOrder order, TicketCheckoutOrderEventKind kind, double daysAgo, Func<Task<CheckoutMutationResult>> step)
        {
            if (await HappenedAsync(order.Id, kind))
                return;
            demo.Clock.Now = Ago(daysAgo);
            var result = await step();
            // A refund the platform declines is refused and still on the timeline: that is the story.
            if (!result.Succeeded && !await HappenedAsync(order.Id, kind))
                throw new InvalidOperationException($"Could not make demo step {kind} on order {order.Reference}: {result.Refusal}");
        }

        private async Task<bool> HappenedAsync(Guid orderId, TicketCheckoutOrderEventKind kind) =>
            (await Checkout.GetOrderDetailAsync(orderId, ct))!.Timeline.Any(e => e.Kind == kind);

        private async Task<TicketCheckoutTicket?> AdultAsync(TicketCheckoutOrder order) =>
            (await Checkout.GetOrderDetailAsync(order.Id, ct))!.Tickets.FirstOrDefault(t => t.Kind == TicketHolderKind.Adult);

        private async Task<UserInfo?> PersonAsync(int number) =>
            crowd.TryGetValue(DemoCast.HumanKey(number), out var id) && await users.GetUserInfoAsync(id, ct) is { Email: not null } person
                ? person
                : null;

        /// <summary>Checkout finds other people by an address they verified, which every cast member has.</summary>
        private string Email(int number) => string.Create(
            System.Globalization.CultureInfo.InvariantCulture, $"demo-{world.Generation}-{number:D3}@localhost");

        private Instant Ago(double days) => now - Duration.FromDays(days);
    }
}
