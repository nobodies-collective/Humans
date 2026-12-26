using Humans.Base.Authorization;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Email.Contracts;
using Humans.Grants.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Users.Contracts;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Tickets.Tests.Services.Checkout;

public sealed class TicketCheckoutServiceTests : CheckoutServiceFixture
{
    [HumansFact]
    public void Price_PastLastWave_UsesLastWave()
    {
        TicketPrice.For(Ticketing, new LocalDate(2027, 1, 31), []).Should().NotBeNull()
            .And.Subject.As<TicketPrice>().AmountMinor.Should().Be(22500);
        TicketPrice.For(Ticketing, new LocalDate(2027, 2, 1), [])!.AmountMinor.Should().Be(25000);
        TicketPrice.For(Ticketing, new LocalDate(2027, 5, 1), [])!.Wave.Name.Should().Be("Wave 2");
    }

    [HumansFact]
    public void Price_ClassPriceWithDiscounts_NeverBelowZero()
    {
        Ticketing.PriceRules.Add(new TicketPriceRule { GrantProgramId = DiscountProgram, Kind = TicketPriceRuleKind.ClassPrice, AmountMinor = 15000, Label = "Higher price" });
        Ticketing.PriceRules.Add(new TicketPriceRule { GrantProgramId = DiscountProgram, Kind = TicketPriceRuleKind.ClassPrice, AmountMinor = 12500, Label = "Tied price" });
        var price = TicketPrice.For(Ticketing, new LocalDate(2027, 2, 10), [LowIncomeProgram, DiscountProgram])!;
        price.ClassPrice!.Label.Should().Be("Low income");
        price.AmountMinor.Should().Be(7500);

        Ticketing.PriceRules.Add(new TicketPriceRule { GrantProgramId = DiscountProgram, Kind = TicketPriceRuleKind.Discount, AmountMinor = 20000 });
        TicketPrice.For(Ticketing, new LocalDate(2027, 2, 10), [LowIncomeProgram, DiscountProgram])!.AmountMinor.Should().Be(0);
    }

    [HumansFact]
    public async Task Price_Vip_AddsDonationWithoutVat()
    {
        var result = await Service.StartCheckoutAsync(Buy(vip: 100000), BuyerId);

        result.Refusal.Should().BeNull();
        result.PaymentUrl.Should().Be(new Uri("https://pay.example/cs_1"));
        var order = Repo.Orders.Single();
        order.State.Should().Be(TicketCheckoutOrderState.Pending);
        order.PlatformOrderId.Should().Be("cs_1");
        order.TotalMinor.Should().Be(100000);
        await Platform.Received(1).CreateOrderAsync(
            Arg.Is<PlatformOrderRequest>(r =>
                r.OrderId == order.Id
                && r.BuyerName == "Ana García"
                && r.Lines.Count == 2
                && r.Lines[0].Kind == OrderLineKind.Ticket && r.Lines[0].AmountMinor == 22500 && r.Lines[0].VatRate == 0.10m
                && r.Lines[0].HolderName == "Ana García"
                && r.Lines[1].Kind == OrderLineKind.Donation && r.Lines[1].AmountMinor == 77500 && r.Lines[1].VatRate == 0m),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task BuyForOther_KnownHumans_PayPublicPrice()
    {
        Grants.GetActiveGrantsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);
        var katie = Human("katie@example.com", "Katie", "Jones");
        var sarah = Human("sarah@example.com", "Sarah", "Lee");

        var result = await Service.StartCheckoutAsync(
            Buy(others: ["katie@example.com", " SARAH@example.com ", ""]), BuyerId);

        result.Refusal.Should().BeNull();
        var lines = Repo.Orders.Single().Lines;
        lines.Select(l => (l.HolderUserId, l.HolderName, l.AmountMinor)).Should().Equal(
            (BuyerId, "Ana García", 12500), (katie, "Katie Jones", 22500), (sarah, "Sarah Lee", 22500));
        Repo.Orders.Single().TotalMinor.Should().Be(57500);

        await PayAsync("cs_1");

        Repo.Tickets.Select(t => t.HolderUserId).Should().BeEquivalentTo(new Guid?[] { BuyerId, katie, sarah });
        await Provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default);
        await Provisioning.DidNotReceiveWithAnyArgs().ReplaceUnverifiedEmailAsync(default, default, default!, default, default);
    }

    [HumansFact]
    public async Task Checkout_AlreadyHoldsTicket_IsRefused()
    {
        var katie = Human("katie@example.com", "Katie", "Jones");
        await BuyPaidOrderAsync(Buy(), katie);
        var orders = Repo.Orders.Count;
        Human("sarah@example.com", "Sarah", "Lee");

        var result = await Service.StartCheckoutAsync(Buy(others: ["sarah@example.com", "katie@example.com"]), BuyerId);

        result.Refusal.Should().Be("Tickets_Buy_OtherHolds");
        result.RefusalArgument.Should().Be("katie@example.com");
        Repo.Orders.Should().HaveCount(orders);
    }

    [HumansFact]
    public async Task Checkout_OnOtherUnpaidOrder_CountsAsHolding()
    {
        Human("katie@example.com", "Katie", "Jones");
        (await Service.StartCheckoutAsync(Buy(forSelf: false, others: ["katie@example.com"]), OtherBuyerId))
            .Refusal.Should().BeNull();

        (await Service.StartCheckoutAsync(Buy(others: ["katie@example.com"]), BuyerId))
            .Refusal.Should().Be("Tickets_Buy_OtherHolds");
    }

    [HumansFact]
    public async Task BuyForOther_NoLegalName_IsRefused()
    {
        Human("noname@example.com", "", "", u => { u.FirstName = ""; u.LastName = ""; });
        UserEmails.FindByAddressAsync("twice@example.com", true, true, Arg.Any<CancellationToken>())
            .Returns([Row(Guid.NewGuid(), verified: true), Row(Guid.NewGuid(), verified: true)]);

        async Task<string?> RefusalAsync(string email) =>
            (await Service.StartCheckoutAsync(Buy(others: [email]), BuyerId)).Refusal;

        (await RefusalAsync("nobody@example.com")).Should().Be("Tickets_Buy_OtherNotFound");
        (await RefusalAsync("not an email")).Should().Be("Tickets_Buy_OtherNotFound");
        (await RefusalAsync("twice@example.com")).Should().Be("Tickets_Buy_OtherNotFound");
        (await RefusalAsync("noname@example.com")).Should().Be("Tickets_Buy_OtherNeedsName");
        UserEmails.FindByAddressAsync("ana@example.com", true, true, Arg.Any<CancellationToken>()).Returns([Row(BuyerId, verified: true)]);
        (await RefusalAsync("ana@example.com")).Should().Be("Tickets_Buy_OtherIsYou");
        Repo.Orders.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Checkout_TwoAddressesOnePerson_BuysOneTicket()
    {
        var katie = Human("katie@example.com", "Katie", "Jones");
        UserEmails.FindByAddressAsync("k@example.com", true, true, Arg.Any<CancellationToken>()).Returns([Row(katie, verified: true)]);

        (await Service.StartCheckoutAsync(Buy(others: ["katie@example.com", "k@example.com"]), BuyerId)).Refusal.Should().BeNull();
        Repo.Orders.Single().Lines.Count(l => l.HolderUserId == katie).Should().Be(1);

        var many = Enumerable.Range(0, 11).Select(i => (string?)$"p{i}@example.com").ToArray();
        (await Service.StartCheckoutAsync(Buy(forSelf: false, others: many), OtherBuyerId))
            .Refusal.Should().Be("Tickets_Buy_OthersTooMany");
    }

    [HumansFact]
    public async Task LatePayment_HolderBoughtOwn_IsFlagged()
    {
        var katie = Human("katie@example.com", "Katie", "Jones");
        await Service.StartCheckoutAsync(Buy(forSelf: false, others: ["katie@example.com"]), BuyerId);
        Clock.Advance(TicketCheckoutService.CheckoutLifetime + Duration.FromMinutes(1));
        await BuyPaidOrderAsync(Buy(), katie);

        await PayAsync("cs_1");

        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => d.Contains("already held a ticket")), Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task SoldOut_DonationOnly_IsAllowed()
    {
        Ticketing.Capacity = 0;
        (await Service.StartCheckoutAsync(Buy(), BuyerId))
            .Refusal.Should().Be("Tickets_Buy_SoldOut");

        Ticketing.Capacity = 3000;
        Ticketing.Mode = TicketSalesMode.ResaleOnly;
        (await Service.StartCheckoutAsync(Buy(), BuyerId))
            .Refusal.Should().Be("Tickets_Buy_ResaleOnly");
        (await Service.StartCheckoutAsync(Buy(forSelf: false, donation: 5000), BuyerId))
            .Refusal.Should().BeNull();
    }

    [HumansFact]
    public async Task Checkout_PlatformFails_MarksOrderFailed()
    {
        Platform.CreateOrderAsync(Arg.Any<PlatformOrderRequest>(), Arg.Any<CancellationToken>())
            .Returns<PlatformOrderSession>(_ => throw new TicketingPlatformException("nope"));

        var result = await Service.StartCheckoutAsync(Buy(), BuyerId);

        result.Refusal.Should().Be("Tickets_Buy_PlatformFailed");
        Repo.Orders.Single().State.Should().Be(TicketCheckoutOrderState.Failed);
    }

    [HumansFact]
    public async Task WebhookNudge_Repeated_IssuesTicketsOnce()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 455, "ideal", Now));

        await Service.PlatformOrderChangedAsync("test", "cs_1");
        await Service.PlatformOrderChangedAsync("test", "cs_1");

        var order = Repo.Orders.Single();
        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        order.FeeMinor.Should().Be(455);
        order.PaymentMethod.Should().Be("ideal");
        Repo.Tickets.Should().ContainSingle().Which.Barcode.Should().MatchRegex("^H[0-9A-Z]{16}$");
        Repo.Tickets[0].HolderUserId.Should().Be(BuyerId);
        Repo.Tickets[0].PricePaidMinor.Should().Be(22500);
        Repo.Tickets[0].WaveName.Should().Be("Wave 1");
        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutPaid, Arg.Any<string>(), order.Id,
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Refund_OverTicketLines_IsCapped()
    {
        await Service.StartCheckoutAsync(Buy(vip: 40000), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 455, "card", Now));
        await Service.PlatformOrderChangedAsync("test", "cs_1");
        var order = Repo.Orders.Single();
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_1", null));
        var actor = Guid.NewGuid();

        (await Service.As(Caller, actor).RefundAsync(order.Id, 22501, "too much", Guid.NewGuid()))
            .Succeeded.Should().BeFalse();
        (await Service.As(Caller, actor).RefundAsync(order.Id, 10000, "partial", Guid.NewGuid()))
            .Succeeded.Should().BeTrue();
        (await Service.As(Caller, actor).RefundAsync(order.Id, 12501, "rest plus one", Guid.NewGuid()))
            .Succeeded.Should().BeFalse();
        (await Service.As(Caller, actor).RefundAsync(order.Id, 12500, "rest", Guid.NewGuid()))
            .Succeeded.Should().BeTrue();

        await Platform.Received(2).RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        await Platform.Received(1).RefundAsync(
            Arg.Is<RefundRequest>(r => r.PlatformOrderId == "cs_1" && r.AmountMinor == 10000), Arg.Any<CancellationToken>());
        Repo.Refunds.Select(r => r.RefundId).Should().OnlyHaveUniqueItems();
    }

    [HumansFact]
    public async Task Refund_SameFormTwice_SendsMoneyOnce()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_1", null));
        var form = Guid.NewGuid();

        (await Service.As(Caller, AdminId).RefundAsync(order.Id, 5000, "Partly back", form)).Succeeded.Should().BeTrue();
        (await Service.As(Caller, AdminId).RefundAsync(order.Id, 5000, "Partly back", form)).Refusal
            .Should().Contain("No second refund was sent");

        await Platform.Received(1).RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        Repo.Refunds.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Refund_SecondForm_RefundsAgain()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_1", null));

        (await Service.As(Caller, AdminId).RefundAsync(order.Id, 5000, "Partly back", Guid.NewGuid())).Succeeded.Should().BeTrue();
        (await Service.As(Caller, AdminId).RefundAsync(order.Id, 5000, "Partly back", Guid.NewGuid())).Succeeded.Should().BeTrue();

        await Platform.Received(2).RefundAsync(Arg.Is<RefundRequest>(r => r.AmountMinor == 5000), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Refund_HumanRequest_RecordsActor(bool voidTicket)
    {
        var adult = await PaidAdultAsync();
        Audit.ClearReceivedCalls();

        var result = voidTicket
            ? await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Requested return", 5000, Guid.NewGuid())
            : await Service.As(Caller, AdminId).RefundAsync(adult.OrderId, 5000, "Requested return", Guid.NewGuid());

        result.Succeeded.Should().BeTrue();
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutRefunded, "TicketCheckoutOrder", adult.OrderId,
            Arg.Any<string>(), AdminId, null, null);
        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketCheckoutRefunded, Arg.Any<string>(), adult.OrderId,
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Refund_CancellationJob_RecordsAutomation()
    {
        var adult = await PaidAdultAsync();
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        Audit.ClearReceivedCalls();

        await Service.ReconcileOpenOrdersAsync();

        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutRefunded, "TicketCheckoutOrder", adult.OrderId,
            Arg.Any<string>(), "TicketCheckout", null, null);
        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketCheckoutRefunded, Arg.Any<string>(), adult.OrderId,
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task StuckOrder_Cancelled_FreesBuyer()
    {
        var started = await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.GateOpeningDate.Should().Be(Event.GateOpeningDate);
        page.AlreadyHoldsTicket.Should().BeTrue();
        page.OpenOrder!.Id.Should().Be(started.OrderId!.Value);

        (await Service.CancelAsync(started.OrderId.Value, BuyerId)).Refusal.Should().BeNull();
        page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.OpenOrder.Should().BeNull();
        page.AlreadyHoldsTicket.Should().BeFalse();
        (await Service.StartCheckoutAsync(Buy(), BuyerId)).Refusal.Should().BeNull();
    }

    [HumansFact]
    public async Task CancelledOrder_PlatformSaysExpired_StaysCancelled()
    {
        var started = await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));
        await Service.CancelAsync(started.OrderId!.Value, BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Expired, null, null, null));

        await Service.PlatformOrderChangedAsync("test", "cs_1");

        Repo.Orders.Single().State.Should().Be(TicketCheckoutOrderState.Cancelled);

        await PayAsync("cs_1");
        Repo.Orders.Single().State.Should().Be(TicketCheckoutOrderState.Paid);
    }

    [HumansFact]
    public async Task Checkout_TwoEvents_CheckHoldingsPerEvent()
    {
        Settings.GetActiveEventSettings().Returns((EventSettingsInfo?)null);
        var other = new EventSettingsInfo(Guid.NewGuid(), "Elsewhere 2027", 2027, "Europe/Madrid", new LocalDate(2027, 9, 1),
            -7, 5, 8, new Dictionary<int, int>(), null, null);
        Settings.GetEventSettingsByIdAsync(other.Id, Arg.Any<CancellationToken>()).Returns(other);
        var otherTicketing = new TicketingSettings
        {
            Id = Guid.NewGuid(),
            EventSettingsId = other.Id,
            PlatformKey = "test",
            PlatformEventRef = "elsewhere-platform",
            Mode = TicketSalesMode.Open,
            Capacity = 10,
            Waves = [new TicketSalesWave { Name = "Only", EndsOn = new LocalDate(2027, 8, 1), PriceMinor = 9000 }],
        };
        Repo.Settings.Add(otherTicketing);

        (await Service.StartCheckoutAsync(Buy(), BuyerId)).Refusal.Should().BeNull();
        var pages = await Service.GetBuyPagesAsync(BuyerId);

        pages.Select(p => p.EventName).Should().Equal("Nowhere 2027", "Elsewhere 2027");
        pages[0].AlreadyHoldsTicket.Should().BeTrue();
        pages[1].AlreadyHoldsTicket.Should().BeFalse();
        (await Service.StartCheckoutAsync(Buy(settingsId: otherTicketing.Id), BuyerId))
            .Refusal.Should().BeNull();
        Repo.Orders.Last().TotalMinor.Should().Be(9000);
        await Platform.Received(1).CreateOrderAsync(
            Arg.Is<PlatformOrderRequest>(r => r.PlatformEventRef == "elsewhere-platform"), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Timeline_Steps_RecordActor()
    {
        Platform.CreateOrderAsync(Arg.Any<PlatformOrderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderSession("cs_1", new Uri("https://pay.example/cs_1"), new Uri("https://admin.example/cs_1")));
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 455, "card", Now));
        await Service.PlatformOrderChangedAsync("test", "cs_1");
        var order = Repo.Orders.Single();
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_1", null));
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 455, "card", Now, RefundedMinor: 5000));
        var admin = Guid.NewGuid();
        await Service.As(Caller, admin).RefundAsync(order.Id, 5000, "can't come", Guid.NewGuid());

        var detail = (await Service.GetOrderDetailAsync(order.Id))!;
        order.AdminUrl.Should().Be("https://admin.example/cs_1");
        detail.Timeline.Select(e => e.Kind).Should().Equal(
            TicketCheckoutOrderEventKind.Created,
            TicketCheckoutOrderEventKind.CheckoutOpened,
            TicketCheckoutOrderEventKind.StateChanged,
            TicketCheckoutOrderEventKind.TicketsIssued,
            TicketCheckoutOrderEventKind.RefundRequested,
            TicketCheckoutOrderEventKind.RefundSettled,
            TicketCheckoutOrderEventKind.RefundedTotalChanged);
        detail.Timeline[0].ActorUserId.Should().Be(BuyerId);
        detail.Timeline[2].ActorUserId.Should().BeNull();
        detail.Timeline[4].ActorUserId.Should().Be(admin);
        detail.Timeline.Should().NotContain(e => e.Detail.Contains("García", StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task Refund_UnpaidOrder_IsRefused()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);

        (await Service.As(Caller, Guid.NewGuid()).RefundAsync(Repo.Orders.Single().Id, 100, "nope", Guid.NewGuid()))
            .Succeeded.Should().BeFalse();
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData("Valid", 1)]
    [InlineData("Offered", 1)]
    [InlineData("Resold", 0)]
    [InlineData("Void", 0)]
    public async Task GetHeldTicketCountAsync_TicketState_MatchesBuyPage(string state, int count)
    {
        Repo.Tickets.Add(new TicketCheckoutTicket
        {
            Id = Guid.NewGuid(),
            TicketingSettingsId = Ticketing.Id,
            HolderUserId = BuyerId,
            State = Enum.Parse<TicketCheckoutTicketState>(state),
        });

        (await Service.GetHeldTicketCountAsync(BuyerId)).Should().Be(count);
        (await Service.GetBuyPagesAsync(BuyerId)).Single().AlreadyHoldsTicket.Should().Be(count > 0);
    }

    [HumansTheory]
    [InlineData(true, 4)]
    [InlineData(false, 6)]
    public async Task GetHeldTicketCountAsync_EventScope_CountsRelevantEvents(bool active, int count)
    {
        Ticketing.Mode = TicketSalesMode.Closed;
        if (!active)
            Settings.GetActiveEventSettings().Returns((EventSettingsInfo?)null);
        var previous = new TicketingSettings { Id = Guid.NewGuid(), EventSettingsId = Guid.NewGuid(), Mode = TicketSalesMode.Closed };
        var upcoming = new TicketingSettings { Id = Guid.NewGuid(), EventSettingsId = Guid.NewGuid(), Mode = TicketSalesMode.Open };
        Repo.Settings.AddRange([previous, upcoming]);
        foreach (var (sale, tickets) in new[] { (Ticketing, 1), (previous, 2), (upcoming, 3) })
            for (var i = 0; i < tickets; i++)
                Repo.Tickets.Add(new TicketCheckoutTicket
                {
                    Id = Guid.NewGuid(),
                    TicketingSettingsId = sale.Id,
                    HolderUserId = BuyerId,
                    State = TicketCheckoutTicketState.Valid,
                });
        Repo.Tickets.Add(new TicketCheckoutTicket
        {
            Id = Guid.NewGuid(),
            TicketingSettingsId = upcoming.Id,
            HolderUserId = OtherBuyerId,
            State = TicketCheckoutTicketState.Valid,
        });

        (await Service.GetHeldTicketCountAsync(BuyerId)).Should().Be(count);
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetBuyOrderAsync_Viewer_ReturnsPermittedData(bool buyer)
    {
        var ownLine = new TicketCheckoutOrderLine { Kind = OrderLineKind.Ticket, HolderUserId = OtherBuyerId, AmountMinor = 22500 };
        var otherLine = new TicketCheckoutOrderLine { Kind = OrderLineKind.Ticket, HolderUserId = BuyerId, AmountMinor = 22500 };
        var donation = new TicketCheckoutOrderLine { Kind = OrderLineKind.Donation, AmountMinor = 1000 };
        var order = new TicketCheckoutOrder
        {
            Id = Guid.NewGuid(),
            BuyerUserId = BuyerId,
            BuyerEmail = "buyer@example.org",
            TicketingSettingsId = Ticketing.Id,
            PlatformKey = "test",
            PlatformOrderId = "cs_1",
            State = TicketCheckoutOrderState.Paid,
            TotalMinor = 46000,
            PaymentUrl = "https://pay.example/cs_1",
            Lines = [ownLine, otherLine, donation],
        };
        Repo.Orders.Add(order);
        var ownTicket = new TicketCheckoutTicket { Id = Guid.NewGuid(), OrderId = order.Id, HolderUserId = OtherBuyerId };
        var otherTicket = new TicketCheckoutTicket { Id = Guid.NewGuid(), OrderId = order.Id, HolderUserId = BuyerId };
        Repo.Tickets.AddRange([ownTicket, otherTicket]);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, null, null, Now, RefundedMinor: 1000));

        var result = (await Service.As(Caller, buyer ? BuyerId : OtherBuyerId).GetBuyOrderAsync(order.Id))!;

        result.IsBuyer.Should().Be(buyer);
        result.Lines.Should().Equal(buyer ? [ownLine, otherLine, donation] : [ownLine]);
        result.Tickets.Should().Equal(buyer ? [ownTicket, otherTicket] : [ownTicket]);
        result.TotalMinor.Should().Be(buyer ? 46000 : 0);
        result.TicketTotalMinor.Should().Be(buyer ? 45000 : 0);
        result.RefundedMinor.Should().Be(buyer ? 1000 : 0);
        result.PaymentUrl.Should().Be(buyer ? order.PaymentUrl : null);
        order.Lines.Should().Equal(ownLine, otherLine, donation);
        Repo.Tickets.Should().Equal(ownTicket, otherTicket);
        await Platform.Received(1).GetStatusAsync("cs_1");
    }

    [HumansFact]
    public async Task GetBuyOrderAsync_UnrelatedViewer_DoesNotRefresh()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);

        (await Service.As(Caller, OtherBuyerId).GetBuyOrderAsync(Repo.Orders.Single().Id)).Should().BeNull();

        await Platform.DidNotReceiveWithAnyArgs().GetStatusAsync(default!);
    }

    [HumansFact]
    public async Task GetBuyOrderAsync_MissingOrder_ReturnsNull()
    {
        (await Service.As(Caller, BuyerId).GetBuyOrderAsync(Guid.NewGuid())).Should().BeNull();

        await Platform.DidNotReceiveWithAnyArgs().GetStatusAsync(default!);
    }

    [HumansFact]
    public async Task GetBuyOrderAsync_NewPayment_ReturnsIssuedTickets()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        var order = Repo.Orders.Single();
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now));

        var result = (await Service.As(Caller, BuyerId).GetBuyOrderAsync(order.Id))!;

        result.State.Should().Be(TicketCheckoutOrderState.Paid);
        result.Tickets.Should().ContainSingle().Which.HolderUserId.Should().Be(BuyerId);
    }

    [HumansFact]
    public async Task InviteLink_SeveralPeople_SellsToFirst()
    {
        var dan = Human("dan@example.com", "Dan", "Ruiz");
        var cy = Human("cy@example.com", "Cy", "Doe");
        var dansOrder = await BuyPaidOrderAsync(Buy(), dan);
        var mine = await OfferedTicketAsync();
        var dans = Repo.Tickets.Single(t => t.OrderId == dansOrder.Id);
        (await Service.OfferForResaleAsync(dans.Id, dan)).Refusal.Should().BeNull();
        var link = new Uri("https://h.example/r/");
        var sent = new List<EmailMessage>();
        await Email.SendAsync(Arg.Do<EmailMessage>(sent.Add), Arg.Any<CancellationToken>());
        (await Service.InviteBuyersAsync(mine.Id, BuyerId, ["bo@example.com", "cy@example.com"], link, "en")).Refusal.Should().BeNull();
        string TokenFor(string address) => sent.Single(m => string.Equals(m.RecipientEmail, address, StringComparison.Ordinal)).HtmlBody[link.ToString().Length..];
        var boToken = TokenFor("bo@example.com");
        var cyToken = TokenFor("cy@example.com");

        (await Service.StartCheckoutAsync(Buy() with { DirectedToken = boToken }, cy))
            .Refusal.Should().Be("Tickets_Resale_InviteOtherEmail", "a link works only for the address it was sent to");
        var cysOrder = await BuyPaidOrderAsync(Buy() with { DirectedToken = cyToken }, cy);

        cysOrder.Lines.Single().ResaleOfferId.Should().Be(Repo.Offers.Single(o => o.TicketId == mine.Id).Id);
        mine.State.Should().Be(TicketCheckoutTicketState.Resold);
        var page = await Service.GetDirectedBuyPageAsync(boToken, OtherBuyerId);
        page!.InviteTaken.Should().BeTrue();
        page.Unavailable.Should().BeNull();
        var bosOrder = await BuyPaidOrderAsync(Buy() with { DirectedToken = boToken }, OtherBuyerId);
        bosOrder.Lines.Single().ResaleOfferId.Should().Be(Repo.Offers.Single(o => o.TicketId == dans.Id).Id);
        dans.State.Should().Be(TicketCheckoutTicketState.Resold);
    }

    [HumansFact]
    public async Task InviteLink_TakenClassPricedBuyer_GetsNextOffer()
    {
        var dan = Human("dan@example.com", "Dan", "Ruiz");
        var cy = Human("cy@example.com", "Cy", "Doe");
        var dansOrder = await BuyPaidOrderAsync(Buy(), dan);
        var mine = await OfferedTicketAsync();
        var dans = Repo.Tickets.Single(t => t.OrderId == dansOrder.Id);
        (await Service.OfferForResaleAsync(dans.Id, dan)).Refusal.Should().BeNull();
        var link = new Uri("https://h.example/r/");
        var sent = new List<EmailMessage>();
        await Email.SendAsync(Arg.Do<EmailMessage>(sent.Add), Arg.Any<CancellationToken>());
        (await Service.InviteBuyersAsync(mine.Id, BuyerId, ["bo@example.com", "cy@example.com"], link, "en")).Refusal.Should().BeNull();
        string TokenFor(string address) => sent.Single(m => string.Equals(m.RecipientEmail, address, StringComparison.Ordinal)).HtmlBody[link.ToString().Length..];
        var boToken = TokenFor("bo@example.com");
        await BuyPaidOrderAsync(Buy() with { DirectedToken = TokenFor("cy@example.com") }, cy);
        Ticketing.Mode = TicketSalesMode.Open;
        Grants.GetActiveGrantsAsync(OtherBuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);

        var page = await Service.GetDirectedBuyPageAsync(boToken, OtherBuyerId);
        var bosOrder = await BuyPaidOrderAsync(Buy() with { DirectedToken = boToken }, OtherBuyerId);

        page!.InviteTaken.Should().BeTrue();
        var line = bosOrder.Lines.Single();
        line.ResaleOfferId.Should().Be(Repo.Offers.Single(o => o.TicketId == dans.Id).Id, "a link buys from the queue, like the invitation it was");
        line.AmountMinor.Should().Be(page.OwnPrice!.AmountMinor).And.NotBe(12500);
    }

    [HumansFact]
    public async Task EveningBatch_HoldPassed_RefundsOnce()
    {
        var old = await OfferedTicketAsync();
        await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        (await Service.RunResaleRefundBatchAsync()).Should().Be(new ResaleRefundBatch(0, 0, 0, 1));
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());

        (await RefundBatchAsync()).Should().Be(new ResaleRefundBatch(1, 22500, 0, 0));
        (await Service.RunResaleRefundBatchAsync()).Should().Be(new ResaleRefundBatch(0, 0, 0, 0));

        await Platform.Received(1).RefundAsync(
            Arg.Is<RefundRequest>(r => r.PlatformOrderId == "cs_1" && r.AmountMinor == 22500), Arg.Any<CancellationToken>());
        Repo.Offers.Single().RefundId.Should().NotBeNull();
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketResaleRefundBatch, Arg.Any<string>(), Ticketing.Id,
            Arg.Is<string>(d => d.Contains("1 refund", StringComparison.Ordinal)), Arg.Any<string>());
        old.State.Should().Be(TicketCheckoutTicketState.Resold);
    }

    [HumansFact]
    public async Task EveningBatch_BuyerRefunded_HoldsRefund()
    {
        var old = await OfferedTicketAsync();
        var buyer = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        (await Service.As(Caller, AdminId).RefundAsync(buyer.Id, 22500, "changed their mind", Guid.NewGuid())).Succeeded.Should().BeTrue();
        Platform.ClearReceivedCalls();

        (await RefundBatchAsync()).HeldBack.Should().Be(1);
        (await Service.RunResaleRefundBatchAsync()).HeldBack.Should().Be(0);

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        var offer = Repo.Offers.Single();
        offer.RefundId.Should().Be(offer.Id, "held back for good: a later batch never pays it on its own");
        Repo.Refunds.Select(r => r.Refund).Should().ContainSingle(r => r.Id == offer.Id && r.OrderId == old.OrderId && r.State == RefundState.Failed
            && r.FailureReason!.StartsWith("Resale refund held back", StringComparison.Ordinal));
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => d.StartsWith("Resale refund held back", StringComparison.Ordinal)), Arg.Any<string>());
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketResaleRefundBatch, Arg.Any<string>(), Ticketing.Id,
            Arg.Any<string>(), Arg.Any<string>());
    }

    [HumansFact]
    public async Task EveningBatch_MissedChargeback_HoldsRefund()
    {
        await OfferedTicketAsync();
        var buyer = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        Platform.GetStatusAsync(buyer.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, ChargedBackMinor: 22500));

        (await RefundBatchAsync()).HeldBack.Should().Be(1);

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        Repo.Orders.Single(o => o.Id == buyer.Id).ChargedBackMinor.Should().Be(22500);
    }

    [HumansFact]
    public async Task EveningBatch_PlatformUnreadable_PaysNothing()
    {
        await OfferedTicketAsync();
        var buyer = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        Platform.GetStatusAsync(buyer.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns<PlatformOrderStatus>(_ => throw new HttpRequestException("down"));

        (await RefundBatchAsync()).Should().Be(new ResaleRefundBatch(0, 0, 0, 1));
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());

        Platform.GetStatusAsync(buyer.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now));
        (await Service.RunResaleRefundBatchAsync()).Should().Be(new ResaleRefundBatch(1, 22500, 0, 0));
    }

    [HumansFact]
    public async Task SalesClose_UnsoldOffer_TellsHolderOnce()
    {
        var old = await OfferedTicketAsync();
        await Service.ReconcileOpenOrdersAsync();
        await Delivery.DidNotReceiveWithAnyArgs().ResaleUnsoldAsync(default);

        Ticketing.Mode = TicketSalesMode.Closed;
        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Delivery.Received(1).ResaleUnsoldAsync(old.Id, Arg.Any<CancellationToken>());
        Repo.Offers.Single().UnsoldNotifiedAt.Should().Be(Now);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);
        Repo.Events.Should().Contain(e => e.OrderId == old.OrderId && e.Kind == TicketCheckoutOrderEventKind.ResaleUnsold);
    }

    [HumansFact]
    public async Task UnsoldNotice_NotQueued_IsRetried()
    {
        var old = await OfferedTicketAsync();
        Ticketing.Mode = TicketSalesMode.Closed;
        Delivery.ResaleUnsoldAsync(old.Id, Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("queue down"), _ => Task.CompletedTask);

        await Service.ReconcileOpenOrdersAsync();
        Repo.Offers.Single().UnsoldNotifiedAt.Should().BeNull();
        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Delivery.Received(2).ResaleUnsoldAsync(old.Id, Arg.Any<CancellationToken>());
        Repo.Offers.Single().UnsoldNotifiedAt.Should().Be(Now);
        Repo.Events.Count(e => e.Kind == TicketCheckoutOrderEventKind.ResaleUnsold).Should().Be(1);
    }

    [HumansFact]
    public async Task SalesClose_OneOfferFails_TellsNextHolder()
    {
        await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        var other = Repo.Tickets.Single();
        await OfferedTicketAsync();
        (await Service.OfferForResaleAsync(other.Id, OtherBuyerId)).Refusal.Should().BeNull();
        Repo.BrokenOffer = Repo.Offers[0].Id;
        Ticketing.Mode = TicketSalesMode.Closed;

        await Service.ReconcileOpenOrdersAsync();

        Repo.Offers[1].UnsoldNotifiedAt.Should().Be(Now);
    }

    [HumansFact]
    public async Task Order_FailsOrLapses_TellsBuyerOnce()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Failed, null, null, null));

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Delivery.Received(1).PaymentEndedAsync(Repo.Orders.Single().Id, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Checkout_BlankChildNames_AreIgnored()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new(null, null), new("  ", null), new("Kid García", null)] }, BuyerId);

        order.TotalMinor.Should().Be(27500);
        Repo.Tickets.Should().ContainSingle(t => t.Kind == TicketHolderKind.Child);
    }

    [HumansFact]
    public async Task Price_Children_UsePickedChildType()
    {
        Ticketing.ChildTypes =
        [
            new TicketChildType { Name = "Under 6", UnderAge = 6, PriceMinor = 0 },
            new TicketChildType { Name = "Under 13", UnderAge = 13, PriceMinor = 5000 },
        ];
        (await Service.StartCheckoutAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid", "with two types the buyer must pick one");
        (await Service.StartCheckoutAsync(Buy() with { Children = [new("Kid García", "Teen")] }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid");

        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Baby García", "Under 6"), new("Kid García", "Under 13")] }, BuyerId);

        order.TotalMinor.Should().Be(27500);
        Repo.Tickets.Where(t => t.Kind == TicketHolderKind.Child).Select(t => (t.HolderName, t.WaveName, t.PricePaidMinor))
            .Should().BeEquivalentTo([("Baby García", "Under 6", 0L), ("Kid García", "Under 13", 5000L)]);
    }

    [HumansFact]
    public async Task Donation_UnknownPurpose_IsRefused()
    {
        (await Service.StartCheckoutAsync(Buy(donation: 1000) with { DonationPurpose = "Art" }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid", "the event names no purposes");

        Ticketing.DonationPurposes = ["Art", "Low income pool"];
        var order = await BuyPaidOrderAsync(Buy(donation: 1000) with { DonationPurpose = "Low income pool" }, BuyerId);

        order.Lines.Single(l => l.Kind == OrderLineKind.Donation).DonationPurpose.Should().Be("Low income pool");
    }

    [HumansFact]
    public async Task Settings_DuplicateTypeNames_AreRefused()
    {
        TicketingSettingsSave Save() => new(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.Open, null, 3000, 0.10m,
            Ticketing.Waves, [], []);

        (await Service.As(Caller, AdminId).SaveTicketingSettingsAsync(Save() with
        {
            ChildTypes = [new() { Name = "Child", UnderAge = 13, PriceMinor = 0 }, new() { Name = "child", UnderAge = 6, PriceMinor = 0 }],
        })).Refusal.Should().Contain("Child tickets need distinct names");
        (await Service.As(Caller, AdminId).SaveTicketingSettingsAsync(Save() with { DonationPurposes = ["Art", " Art "] }))
            .Refusal.Should().Contain("Donation purposes need distinct names");

        (await Service.As(Caller, AdminId).SaveTicketingSettingsAsync(Save() with
        {
            ChildTypes = [new() { Name = "Under 13 ", UnderAge = 13, PriceMinor = 5000 }, new() { Name = "Under 6", UnderAge = 6, PriceMinor = 0 }],
            DonationPurposes = [" Art "],
        })).Refusal.Should().BeNull();
        var saved = await Repo.GetTicketingSettingsAsync(Ticketing.Id);
        saved!.ChildTypes.Select(c => c.Name).Should().Equal("Under 6", "Under 13");
        saved.DonationPurposes.Should().Equal("Art");
    }

    [HumansFact]
    public async Task Checkout_ChildrenNoChildPrice_IsRefused()
    {
        (await Service.StartCheckoutAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid");

        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);

        order.TotalMinor.Should().Be(27500);
        var adult = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Adult);
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);
        child.ParentTicketId.Should().Be(adult.Id);
        child.HolderName.Should().Be("Kid García");
        child.PricePaidMinor.Should().Be(5000);
    }

    [HumansFact]
    public async Task Checkout_RulesAccepted_KeepsVersionOnOrder()
    {
        Ticketing.TermsFolder = "TicketRules/2027";
        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(RulesAt("abc123"));
        Rules.Permalink("TicketRules/2027", "abc123").Returns(new Uri("https://github.com/o/legal/tree/abc123/TicketRules/2027"));

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.Unavailable.Should().BeNull();
        page.Terms!.Texts.Keys.Should().BeEquivalentTo("es", "en");
        (await Service.StartCheckoutAsync(Buy() with { TermsFolder = "TicketRules/2027", TermsVersion = "abc123" }, BuyerId)).Refusal.Should().Be("Tickets_Buy_TermsRequired");
        Repo.Orders.Should().BeEmpty();

        (await Service.StartCheckoutAsync(Buy() with { AcceptTerms = true, TermsFolder = "TicketRules/2027", TermsVersion = "abc123" }, BuyerId)).Refusal.Should().BeNull();
        var order = Repo.Orders.Single();
        order.TermsFolder.Should().Be("TicketRules/2027");
        order.TermsVersion.Should().Be("abc123");
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.TermsAccepted
            && e.Detail.Contains("https://github.com/o/legal/tree/abc123/TicketRules/2027"));
    }

    [HumansFact]
    public async Task Checkout_RulesChangedOrUnreadable_IsRefused()
    {
        Ticketing.TermsFolder = "TicketRules/2027";
        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(RulesAt("def456"));

        (await Service.StartCheckoutAsync(Buy() with { AcceptTerms = true, TermsFolder = "TicketRules/2027", TermsVersion = "abc123" }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_TermsChanged");

        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(RulesAt("abc123"));
        (await Service.StartCheckoutAsync(Buy() with { AcceptTerms = true, TermsFolder = "TicketRules/2026", TermsVersion = "abc123" }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_TermsChanged");

        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(TicketRulesRead.Failed("GitHub could not be reached."));
        (await Service.GetBuyPagesAsync(BuyerId)).Single().Unavailable.Should().Be("Tickets_Buy_TermsUnavailable");
        (await Service.StartCheckoutAsync(Buy() with { AcceptTerms = true, TermsFolder = "TicketRules/2027", TermsVersion = "abc123" }, BuyerId))
            .Refusal.Should().Be("Tickets_Buy_TermsUnavailable");
        Repo.Orders.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Checkout_NoRulesFolder_RecordsNoAcceptance()
    {
        (await Service.StartCheckoutAsync(Buy(), BuyerId)).Refusal.Should().BeNull();

        Repo.Orders.Single().TermsVersion.Should().BeNull();
        Repo.Events.Should().NotContain(e => e.Kind == TicketCheckoutOrderEventKind.TermsAccepted);
        await Rules.DidNotReceiveWithAnyArgs().GetAsync(default!);
    }

    [HumansFact]
    public async Task Checkout_SwitchedOffFeatures_AreRefused()
    {
        Ticketing.Switches = new TicketingSwitches { PartnerTickets = false, Donations = false, MailingListOptIn = false };

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.OffersOthers.Should().BeFalse();
        page.OffersDonations.Should().BeFalse();
        page.AskMarketing.Should().BeFalse();
        Human("katie@example.com", "Katie", "Jones");
        (await Service.StartCheckoutAsync(Buy(others: ["katie@example.com"]), BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid");
        (await Service.StartCheckoutAsync(Buy(vip: 40000), BuyerId)).Refusal.Should().Be("Tickets_Buy_Invalid");
        (await Service.StartCheckoutAsync(Buy(donation: 1000), BuyerId)).Refusal.Should().Be("Tickets_Buy_Invalid");
        Repo.Orders.Should().BeEmpty();

        await Service.StartCheckoutAsync(Buy() with { MarketingOptIn = true }, BuyerId);
        await Preferences.DidNotReceiveWithAnyArgs().UpdatePreferenceAsync(default, default, default, default!);
    }

    [HumansFact]
    public async Task Settings_NoSwitches_SellDefaultScheme()
    {
        Ticketing.Switches = null;

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.OffersOthers.Should().BeTrue();
        page.OffersDonations.Should().BeTrue();
    }

    [HumansFact]
    public async Task Resale_SwitchedOff_RefusesOffers()
    {
        Ticketing.Switches = new TicketingSwitches { Resale = ResaleScheme.Off };
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);

        (await Service.GetHeldTicketsAsync(BuyerId)).Single().CanOffer.Should().BeFalse();
        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_Closed");
        ticket.State.Should().Be(TicketCheckoutTicketState.Valid);

        var save = new TicketingSettingsSave(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.ResaleOnly, null, 100, 0.1m,
            [], [], [])
        {
            Switches = new TicketingSwitches { Resale = ResaleScheme.Off },
        };
        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(save)).Refusal.Should().Be("Resale only needs resale switched on.");
    }

    [HumansFact]
    public async Task RulesFolder_NotPlainPath_IsRefused()
    {
        TicketingSettingsSave Save(string folder) => new(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.Open, null, 3000, 0.10m,
            Ticketing.Waves, [], [])
        { TermsFolder = folder };

        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(Save("../secrets"))).Refusal.Should().Contain("path in the legal repo");
        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(TicketRulesRead.Failed("It has no English file (NORMAS-en.md)."));
        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(Save("TicketRules/2027"))).Refusal.Should().Contain("It has no English file");

        Rules.GetAsync("TicketRules/2027", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(RulesAt("abc123"));
        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(Save("TicketRules/2027"))).Refusal.Should().BeNull();
        Repo.Settings.Single().TermsFolder.Should().Be("TicketRules/2027");
        await Rules.Received().GetAsync("TicketRules/2027", true, Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task OfferForResaleAsync_ClosingBoundary_MatchesHolderAction(int seconds, bool available)
    {
        var ticket = await PaidAdultAsync();
        Ticketing.ResaleOpenedAt = null;
        Ticketing.SalesCloseAt = Now + Duration.FromSeconds(seconds);

        var canOffer = (await Service.GetHeldTicketsAsync(BuyerId)).Single().CanOffer;
        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Succeeded.Should().Be(available);
        canOffer.Should().Be(available);
    }

    [HumansTheory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task InviteBuyersAsync_ClosingBoundary_MatchesHolderAction(int seconds, bool available)
    {
        var ticket = await OfferedTicketAsync();
        Ticketing.SalesCloseAt = Now + Duration.FromSeconds(seconds);

        var canInvite = (await Service.GetHeldTicketsAsync(BuyerId)).Single().CanInvite;
        var result = await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en");
        result.Succeeded.Should().Be(available);
        canInvite.Should().Be(available);
        if (!available)
            result.Refusal.Should().Be("Tickets_Resale_Closed");
    }

    [HumansFact]
    public async Task GetHeldTicketsAsync_ResalePaused_HidesInvitationAction()
    {
        var ticket = await OfferedTicketAsync();
        Ticketing.Mode = TicketSalesMode.Open;
        Ticketing.ResaleOpenedAt = null;

        (await Service.GetHeldTicketsAsync(BuyerId)).Single().CanInvite.Should().BeFalse();
        (await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotOpenYet");
    }

    [HumansTheory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void ResaleSelling_ClosingBoundary_UsesSnapshotTime(int seconds, bool selling)
    {
        Ticketing.SalesCloseAt = Now + Duration.FromSeconds(seconds);
        var model = new Humans.Tickets.Controllers.ResaleViewModel(Ticketing.Id, "Event", Ticketing, [],
            new Dictionary<Guid, TicketCheckoutOrder>(), Now);

        model.ResaleSelling.Should().Be(selling);
    }

    [HumansFact]
    public async Task Resale_SwitchedOff_WithdrawsOpenOffers()
    {
        var ticket = await OfferedTicketAsync();

        await SaveResaleOffAsync();

        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Withdrawn);
        ticket.State.Should().Be(TicketCheckoutTicketState.Valid);
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.ResaleWithdrawn && e.Detail.Contains("resale switched off"));
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketResaleWithdrawn, Arg.Any<string>(), ticket.OrderId,
            Arg.Is<string>(d => d.Contains("resale switched off")), BuyerId, Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Offer_ResaleOffOrderEnds_IsWithdrawn()
    {
        var ticket = await OfferedTicketAsync();
        var pending = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);

        await SaveResaleOffAsync();
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Reserved);

        Platform.GetStatusAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));
        (await Service.CancelAsync(pending.OrderId!.Value, OtherBuyerId)).Refusal.Should().BeNull();
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Withdrawn);
        ticket.State.Should().Be(TicketCheckoutTicketState.Valid);
    }

    [HumansFact]
    public async Task Resale_QueueOnly_EndsInvitations()
    {
        var old = await OfferedTicketAsync();
        EmailMessage? sent = null;
        await Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>());
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().BeNull();
        var token = sent!.HtmlBody["https://h.example/r/".Length..];
        (await Service.GetDirectedBuyPageAsync(token, OtherBuyerId)).Should().NotBeNull();

        var save = new TicketingSettingsSave(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.ResaleOnly, null, 3000, 0.10m,
            Ticketing.Waves, [], [])
        {
            Switches = new TicketingSwitches { Resale = ResaleScheme.Queue },
        };
        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(save)).Refusal.Should().BeNull();

        Repo.Offers.Single().Invites.Should().BeEmpty();
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.ResaleInviteCancelled);
        var held = (await Service.GetHeldTicketsAsync(BuyerId)).Single();
        held.DirectedActive.Should().BeFalse();
        held.CanInvite.Should().BeFalse();
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotFound");
        (await Service.GetDirectedBuyPageAsync(token, OtherBuyerId)).Should().BeNull();
        (await Service.StartCheckoutAsync(Buy() with { DirectedToken = token }, OtherBuyerId))
            .Refusal.Should().Be("Tickets_Resale_InviteNotFound");

        var queued = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        queued.Lines.Single().ResaleOfferId.Should().Be(Repo.Offers.Single().Id);
    }

    [HumansFact]
    public async Task MailingListOptIn_ChoiceOnRecord_IsNotSaved()
    {
        await Service.StartCheckoutAsync(Buy() with { MarketingOptIn = true }, BuyerId);

        await Preferences.Received(1).UpdatePreferenceAsync(BuyerId, MessageCategory.Marketing, false, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Resale_SeveralOffers_SellsOldestFirst()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var old = await OfferedTicketAsync(Buy() with { Children = [new("Kid García", null)] });
        var offer = Repo.Offers.Single();
        offer.RefundOwedMinor.Should().Be(27500);
        old.State.Should().Be(TicketCheckoutTicketState.Offered);

        var order = await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        order.Lines.Single().ResaleOfferId.Should().Be(offer.Id);
        offer.State.Should().Be(TicketResaleOfferState.Sold);
        offer.SoldToOrderId.Should().Be(order.Id);
        old.State.Should().Be(TicketCheckoutTicketState.Resold);
        Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child).State.Should().Be(TicketCheckoutTicketState.Void);
        Repo.Tickets.Single(t => t.OrderId == order.Id).HolderUserId.Should().Be(OtherBuyerId);
        await Delivery.Received(1).ResaleSoldAsync(old.Id, 27500, Arg.Any<CancellationToken>());
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        offer.RefundId.Should().BeNull();

        await RefundBatchAsync();

        await Platform.Received(1).RefundAsync(
            Arg.Is<RefundRequest>(r => r.PlatformOrderId == "cs_1" && r.AmountMinor == 27500), Arg.Any<CancellationToken>());
        offer.RefundId.Should().NotBeNull();
        Repo.Events.Should().Contain(e => e.OrderId == old.OrderId && e.Kind == TicketCheckoutOrderEventKind.ResaleSold);
    }

    [HumansFact]
    public async Task Offer_HeldByUnpaidOrder_CannotWithdraw()
    {
        var old = await OfferedTicketAsync();
        var pending = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Reserved);

        (await Service.WithdrawOfferAsync(old.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_InCheckout");
        Platform.GetStatusAsync("cs_2", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));
        (await Service.CancelAsync(pending.OrderId!.Value, OtherBuyerId)).Refusal.Should().BeNull();
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);

        (await Service.WithdrawOfferAsync(old.Id, BuyerId)).Refusal.Should().BeNull();
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Withdrawn);
        old.State.Should().Be(TicketCheckoutTicketState.Valid);
    }

    [HumansFact]
    public async Task Offer_TicketUsedAtGate_IsRefused()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);
        Admitted.Add(ticket.Barcode);

        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_NotOfferable");
        ticket.State.Should().Be(TicketCheckoutTicketState.Valid);
        Repo.Offers.Should().BeEmpty();
    }

    [HumansFact]
    public async Task OfferForResaleAsync_AdmittedCompanion_Refuses()
    {
        var adult = await PaidAdultAsync();
        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Support", false)).Succeeded.Should().BeTrue();
        var companion = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion);
        companion.OrderId.Should().NotBe(adult.OrderId);
        Admitted.Add(companion.Barcode);

        var result = await Service.OfferForResaleAsync(adult.Id, BuyerId);

        result.Refusal.Should().Be("Tickets_Resale_NotOfferable");
        adult.State.Should().Be(TicketCheckoutTicketState.Valid);
        Repo.Offers.Should().BeEmpty();
    }

    [HumansFact]
    public async Task InviteBuyersAsync_AdmittedCompanion_Refuses()
    {
        var adult = await PaidAdultAsync();
        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Support", false)).Succeeded.Should().BeTrue();
        (await Service.OfferForResaleAsync(adult.Id, BuyerId)).Succeeded.Should().BeTrue();
        Admitted.Add(Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion).Barcode);

        var result = await Service.InviteBuyersAsync(adult.Id, BuyerId, ["bo@example.com"],
            new Uri("https://h.example/r/"), "en");

        result.Refusal.Should().Be("Tickets_Resale_NotOfferable");
        Repo.Offers.Single().Invites.Should().BeEmpty();
        Repo.Offers.Single().DirectedInviteCount.Should().Be(0);
    }

    [HumansFact]
    public async Task StartCheckoutAsync_DirectedAdmittedCompanion_Refuses()
    {
        var adult = await PaidAdultAsync();
        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Support", false)).Succeeded.Should().BeTrue();
        (await Service.OfferForResaleAsync(adult.Id, BuyerId)).Succeeded.Should().BeTrue();
        EmailMessage? sent = null;
        Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var link = new Uri("https://h.example/Tickets/Buy/Resale/");
        (await Service.InviteBuyersAsync(adult.Id, BuyerId, ["bo@example.com"], link, "en")).Succeeded.Should().BeTrue();
        var token = sent!.HtmlBody[link.AbsoluteUri.Length..];
        Ticketing.Mode = TicketSalesMode.ResaleOnly;
        Admitted.Add(Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion).Barcode);
        var orders = Repo.Orders.Count;

        var result = await Service.StartCheckoutAsync(Buy() with { DirectedToken = token }, OtherBuyerId);

        result.Refusal.Should().Be("Tickets_Buy_ResaleOnly");
        Repo.Orders.Should().HaveCount(orders);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);
    }

    [HumansFact]
    public async Task Offer_ChildUsedAtGate_IsRefused()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);
        var adult = Repo.Tickets.Single(t => t.OrderId == order.Id && t.Kind == TicketHolderKind.Adult);
        Admitted.Add(Repo.Tickets.Single(t => t.OrderId == order.Id && t.Kind == TicketHolderKind.Child).Barcode);

        (await Service.OfferForResaleAsync(adult.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_NotOfferable");
    }

    [HumansFact]
    public async Task OfferSale_TicketUsedAtGate_NeverSells()
    {
        var old = await OfferedTicketAsync();
        Admitted.Add(old.Barcode);

        (await Service.StartCheckoutAsync(Buy(), OtherBuyerId)).Refusal.Should().Be("Tickets_Buy_ResaleOnly");
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotOfferable");
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);
    }

    [HumansFact]
    public async Task OfferInvite_ChildUsedAtGate_IsRefused()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);
        var adult = Repo.Tickets.Single(t => t.OrderId == order.Id && t.Kind == TicketHolderKind.Adult);
        (await Service.OfferForResaleAsync(adult.Id, BuyerId)).Refusal.Should().BeNull();
        Admitted.Add(Repo.Tickets.Single(t => t.OrderId == order.Id && t.Kind == TicketHolderKind.Child).Barcode);

        (await Service.InviteBuyersAsync(adult.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotOfferable");
    }

    [HumansFact]
    public async Task OfferActions_NonHolder_AreRefused()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);

        (await Service.OfferForResaleAsync(ticket.Id, OtherBuyerId)).Refusal.Should().Be("Tickets_Resale_NotFound");
        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Refusal.Should().BeNull();
        (await Service.WithdrawOfferAsync(ticket.Id, OtherBuyerId)).Refusal.Should().Be("Tickets_Resale_NotFound");
        (await Service.InviteBuyersAsync(ticket.Id, OtherBuyerId, ["x@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotFound");
        (await Service.CancelInviteAsync(ticket.Id, OtherBuyerId)).Refusal.Should().Be("Tickets_Resale_NotFound");
        ticket.State.Should().Be(TicketCheckoutTicketState.Offered);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartCheckoutAsync_InvitationForOthers_LeavesOfferOpen(bool forSelf)
    {
        var ticket = await OfferedTicketAsync();
        const string other = "cy@example.com";
        Human(other, "Cy", "Doe");
        var link = new Uri("https://h.example/r/");
        EmailMessage? sent = null;
        await Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>());
        await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], link, "en");
        var command = Buy(forSelf, others: [other]) with { DirectedToken = sent!.HtmlBody[link.ToString().Length..] };

        var result = await Service.StartCheckoutAsync(command, OtherBuyerId);

        result.Refusal.Should().Be("Tickets_Resale_InviteSelfOnly");
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);
    }

    [HumansFact]
    public async Task DirectedOffer_OtherEmail_CannotBuy()
    {
        var old = await OfferedTicketAsync();
        EmailMessage? sent = null;
        await Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>());

        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/Tickets/Buy/Resale/"), "en"))
            .Refusal.Should().BeNull();

        sent!.RecipientEmail.Should().Be("bo@example.com");
        var token = sent.HtmlBody["https://h.example/Tickets/Buy/Resale/".Length..];
        Repo.Offers.Single().Invites.Single().TokenHash.Should().Be(TicketCheckoutService.HashToken(token)).And.NotBe(token);
        (await Service.StartCheckoutAsync(Buy() with { DirectedToken = "wrong" }, OtherBuyerId))
            .Refusal.Should().Be("Tickets_Resale_InviteNotFound");

        var order = await BuyPaidOrderAsync(Buy() with { DirectedToken = token }, OtherBuyerId);

        Repo.Offers.Single().DirectedUsedAt.Should().Be(Now);
        old.State.Should().Be(TicketCheckoutTicketState.Resold);
        Repo.Events.Should().Contain(e => e.OrderId == order.Id && e.Kind == TicketCheckoutOrderEventKind.ResaleInviteUsed);
        Repo.Events.Should().Contain(e => e.OrderId == old.OrderId && e.Kind == TicketCheckoutOrderEventKind.ResaleInvited);
    }

    [HumansFact]
    public async Task InvitedTicket_InQueue_SellsToFirstBuyer()
    {
        var old = await OfferedTicketAsync();
        EmailMessage? sent = null;
        await Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>());
        await Service.InviteBuyersAsync(old.Id, BuyerId, ["someone@example.com"], new Uri("https://h.example/r/"), "en");
        var token = sent!.HtmlBody["https://h.example/r/".Length..];

        Clock.Advance(Duration.FromDays(60));
        await Service.ReconcileOpenOrdersAsync();
        Repo.Offers.Single().Invites.Should().ContainSingle();

        var queued = await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        queued.Lines.Single().ResaleOfferId.Should().Be(Repo.Offers.Single().Id);
        Repo.Offers.Single().DirectedUsedAt.Should().BeNull();
        Repo.Events.Should().NotContain(e => e.Kind == TicketCheckoutOrderEventKind.ResaleInviteUsed);
        (await Service.GetDirectedBuyPageAsync(token, OtherBuyerId))!.Unavailable.Should().Be("Tickets_Resale_InviteOtherEmail");
    }

    [HumansFact]
    public async Task Resale_Paused_StopsInviteLink()
    {
        var old = await OfferedTicketAsync();
        EmailMessage? sent = null;
        await Email.SendAsync(Arg.Do<EmailMessage>(m => sent = m), Arg.Any<CancellationToken>());
        await Service.InviteBuyersAsync(old.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en");
        var token = sent!.HtmlBody["https://h.example/r/".Length..];

        Ticketing.Mode = TicketSalesMode.Open;
        await Service.As(Caller, BuyerId).SetResaleOpenAsync(Ticketing.Id, false);

        (await Service.StartCheckoutAsync(Buy() with { DirectedToken = token }, OtherBuyerId))
            .Refusal.Should().Be("Tickets_Resale_NotSelling");
        (await Service.GetDirectedBuyPageAsync(token, OtherBuyerId))!.Unavailable.Should().Be("Tickets_Resale_NotSelling");
    }

    [HumansFact]
    public async Task SetResaleOpenAsync_NobodyCaller_IsDenied()
    {
        Caller.AsNobody();

        await FluentActions.Awaiting(() => Service.SetResaleOpenAsync(Ticketing.Id, true))
            .Should().ThrowAsync<AccessDeniedException>();
        Audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task SetResaleOpenAsync_TicketsAdmin_IsAllowed()
    {
        CallerRoles.IsUserAdminAsync(OtherBuyerId, Arg.Any<CancellationToken>()).Returns(false);
        CallerRoles.HasActiveRoleAsync(OtherBuyerId, TicketsRoles.TicketsAdmin, Arg.Any<CancellationToken>()).Returns(true);

        (await Service.As(Caller, OtherBuyerId).SetResaleOpenAsync(Ticketing.Id, true)).Refusal.Should().BeNull();
    }

    [HumansFact]
    public async Task CancelEventAsync_TicketsAdmin_IsDenied()
    {
        CallerRoles.IsUserAdminAsync(OtherBuyerId, Arg.Any<CancellationToken>()).Returns(false);
        CallerRoles.HasActiveRoleAsync(OtherBuyerId, TicketsRoles.TicketsAdmin, Arg.Any<CancellationToken>()).Returns(true);

        await FluentActions.Awaiting(() => Service.As(Caller, OtherBuyerId).CancelEventAsync(Ticketing.Id, "Storm"))
            .Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task Resale_OpenedOrPaused_IsAudited()
    {
        Ticketing.ResaleOpenedAt = null;
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);
        await Service.OfferForResaleAsync(ticket.Id, BuyerId);
        (await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotOpenYet");

        (await Service.As(Caller, OtherBuyerId).SetResaleOpenAsync(Ticketing.Id, true)).Refusal.Should().BeNull();

        Ticketing.ResaleOpenedAt.Should().Be(Now);
        (await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().BeNull();
        (await Service.As(Caller, OtherBuyerId).SetResaleOpenAsync(Ticketing.Id, false)).Refusal.Should().BeNull();
        Ticketing.ResaleOpenedAt.Should().BeNull();
        await Audit.Received(2).LogAsync(TicketsAuditActions.TicketResaleOpenSet, Arg.Any<string>(), Ticketing.Id,
            Arg.Any<string>(), OtherBuyerId);
    }

    [HumansFact]
    public async Task Resale_SwitchedOff_CannotOpen()
    {
        Ticketing.Switches = new TicketingSwitches { Resale = ResaleScheme.Off };
        Ticketing.ResaleOpenedAt = null;
        (await Service.As(Caller, BuyerId).SetResaleOpenAsync(Ticketing.Id, true)).Refusal
            .Should().Be("Resale is switched off in the ticketing settings.");

        Ticketing.Switches = null;
        await Service.As(Caller, BuyerId).SetResaleOpenAsync(Ticketing.Id, true);
        var save = new TicketingSettingsSave(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.Open, null, 3000, 0.10m,
            Ticketing.Waves, [], []);
        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(save)).Refusal.Should().BeNull();

        Repo.Settings.Single().ResaleOpenedAt.Should().Be(Now);

        (await Service.As(Caller, BuyerId).SaveTicketingSettingsAsync(save with { Switches = new TicketingSwitches { Resale = ResaleScheme.Off } }))
            .Refusal.Should().BeNull();
        Repo.Settings.Single().ResaleOpenedAt.Should().BeNull();
    }

    [HumansFact]
    public async Task ResaleOnly_Pause_IsRefused()
    {
        Ticketing.Mode = TicketSalesMode.ResaleOnly;

        (await Service.As(Caller, BuyerId).SetResaleOpenAsync(Ticketing.Id, false)).Refusal
            .Should().Be("Resale only mode always sells resale; close sales to stop it.");
        Ticketing.ResaleOpenedAt.Should().NotBeNull();
        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketResaleOpenSet, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Any<string>(), Arg.Any<Guid>());
    }

    [HumansFact]
    public async Task Invitation_ResaleNotOpen_Waits()
    {
        Ticketing.ResaleOpenedAt = null;
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);
        await Service.OfferForResaleAsync(ticket.Id, BuyerId);

        (await Service.InviteBuyersAsync(ticket.Id, BuyerId, ["bo@example.com"], new Uri("https://h.example/r/"), "en"))
            .Refusal.Should().Be("Tickets_Resale_NotOpenYet");
        await Email.DidNotReceiveWithAnyArgs().SendAsync(default!);
    }

    [HumansFact]
    public async Task Price_WavePin_UsesWaveAtGrant()
    {
        TicketPrice.For(Ticketing, new LocalDate(2027, 2, 10), [], pinnedOn: new LocalDate(2027, 1, 10))!
            .AmountMinor.Should().Be(22500);

        var pinProgram = Guid.NewGuid();
        Ticketing.PriceRules.Add(new TicketPriceRule { GrantProgramId = pinProgram, Kind = TicketPriceRuleKind.WavePin });
        Clock.Reset(Instant.FromUtc(2027, 2, 10, 12, 0));
        Grants.GetActiveGrantsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(pinProgram, Event.Id, Now)]);

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();

        page.OwnPrice!.AmountMinor.Should().Be(22500);
        page.PublicPrice!.AmountMinor.Should().Be(25000);
    }

    [HumansFact]
    public async Task InvitedOnly_NoEarlyAccess_CannotBuy()
    {
        var invitedProgram = Guid.NewGuid();
        Ticketing.PriceRules.Add(new TicketPriceRule
        {
            GrantProgramId = invitedProgram,
            Kind = TicketPriceRuleKind.EarlyAccess,
            AmountMinor = 2500,
            Label = "Wave zero",
        });
        var secondProgram = Guid.NewGuid();
        Ticketing.PriceRules.Add(new TicketPriceRule
        {
            GrantProgramId = secondProgram,
            Kind = TicketPriceRuleKind.EarlyAccess,
            AmountMinor = 1000,
            Label = "Colaboradores",
        });
        Ticketing.Mode = TicketSalesMode.InvitedOnly;
        Grants.GetActiveGrantsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns([
                new ActiveGrantInfo(invitedProgram, Event.Id, Now),
                new ActiveGrantInfo(secondProgram, Event.Id, Now),
            ]);

        (await Service.GetBuyPagesAsync(OtherBuyerId)).Should().BeEmpty();
        (await Service.GetPublicSalesAsync()).Should().BeEmpty();
        (await Service.StartCheckoutAsync(Buy(), OtherBuyerId)).Refusal.Should().Be("Tickets_Buy_NotOnSale");

        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.OwnPrice!.AmountMinor.Should().Be(20000);
        page.OffersOthers.Should().BeFalse();
        (await Service.StartCheckoutAsync(Buy(others: ["cy@example.com"]), BuyerId))
            .Refusal.Should().Be("Tickets_Buy_Invalid");
        (await Service.StartCheckoutAsync(Buy(), BuyerId)).Refusal.Should().BeNull();
        Repo.Orders.Single().TotalMinor.Should().Be(20000);

        Ticketing.Mode = TicketSalesMode.Open;
        (await Service.GetBuyPagesAsync(BuyerId)).Single().OwnPrice!.AmountMinor.Should().Be(22500);
    }

    [HumansFact]
    public async Task InvitedOnly_NoEarlyAccessRule_IsRefused()
    {
        var ticket = await PaidAdultAsync();
        Ticketing.Mode = TicketSalesMode.InvitedOnly;

        Ticketing.IsResaleSelling(Now).Should().BeFalse();
        (await Service.GetHeldTicketsAsync(BuyerId)).Single(t => t.Ticket.Id == ticket.Id).CanOffer.Should().BeFalse();
        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_Closed");
        var save = new TicketingSettingsSave(Ticketing.Id, Event.Id, "test", null, TicketSalesMode.InvitedOnly, null, 100, 0.1m,
            [], [], Ticketing.PriceRules);
        (await Service.As(Caller, AdminId).SaveTicketingSettingsAsync(save)).Refusal
            .Should().Be("Invited only needs an early access price rule naming the grant program that is invited.");
    }

    [HumansFact]
    public async Task IssueOrRename_NewHolder_DropsCachedHold()
    {
        var newHolder = Guid.NewGuid();
        HoldingsInner.GetUserTicketHoldingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new UserTicketHoldings(0, []));
        await Holdings.GetUserTicketHoldingsAsync(BuyerId);
        await Holdings.GetUserTicketHoldingsAsync(newHolder);

        var ticket = await PaidAdultAsync();
        await Holdings.GetUserTicketHoldingsAsync(BuyerId);
        Provisioning.FindOrCreateUserByEmailAsync("cy@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(newHolder, Created: true));
        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Cy", "cy@example.com", "Agreed by the ticketing lead", false))
            .Refusal.Should().BeNull();
        await Holdings.GetUserTicketHoldingsAsync(newHolder);

        await HoldingsInner.Received(2).GetUserTicketHoldingsAsync(BuyerId, Arg.Any<CancellationToken>());
        await HoldingsInner.Received(2).GetUserTicketHoldingsAsync(newHolder, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Rename_FullPriceTicket_IsAudited()
    {
        var ticket = await PaidAdultAsync();
        var newHolder = Guid.NewGuid();
        Provisioning.FindOrCreateUserByEmailAsync("cy@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(newHolder, Created: true));

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, " Cy Pérez ", "cy@example.com", "Agreed by the ticketing lead", false))
            .Refusal.Should().BeNull();

        ticket.HolderUserId.Should().Be(newHolder);
        ticket.HolderName.Should().Be("Cy Pérez");
        ticket.State.Should().Be(TicketCheckoutTicketState.Valid);
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.Renamed && e.ActorUserId == AdminId
            && !e.Detail.Contains("Cy", StringComparison.Ordinal));
        Repo.Orders.Single(o => o.Id == ticket.OrderId).Lines.Single(l => l.Kind == OrderLineKind.Ticket)
            .HolderUserId.Should().Be(newHolder);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketRenamed, Arg.Any<string>(), ticket.OrderId,
            Arg.Any<string>(), AdminId, newHolder, AuditSubjectTypes.User);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketRenamed, Arg.Any<string>(), ticket.OrderId,
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);
        await Delivery.Received(1).TicketRenamedAsync(ticket.Id, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Rename_AliasOfTicketHolder_IsRefused()
    {
        var ticket = await PaidAdultAsync();
        await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        UserEmails.FindByAddressAsync("bo@example.com", true, true, Arg.Any<CancellationToken>())
            .Returns([Row(OtherBuyerId, verified: true)]);

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Bo", "bo@example.com", "Asked nicely", false))
            .Refusal.Should().Be("That person already holds a ticket for this event.");
        ticket.HolderUserId.Should().Be(BuyerId);
    }

    [HumansFact]
    public async Task Rename_UnverifiedAddress_CreatesNewAccount()
    {
        var ticket = await PaidAdultAsync();
        var row = Row(OtherBuyerId, verified: false);
        var fresh = Guid.NewGuid();
        UserEmails.FindByAddressAsync("bo@example.com", true, false, Arg.Any<CancellationToken>()).Returns([row]);
        Provisioning.ReplaceUnverifiedEmailAsync(OtherBuyerId, row.Id, "bo@example.com", null, ContactSource.Manual,
                Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(fresh, Created: true));

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Bo Smith", "bo@example.com", "Asked nicely", false))
            .Refusal.Should().BeNull();
        ticket.HolderUserId.Should().Be(fresh);
        await Provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default);
    }

    [HumansFact]
    public async Task Rename_NoReasonOrTooLong_IsRefused()
    {
        var ticket = await PaidAdultAsync();

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Cy", "cy@example.com", " ", false))
            .Refusal.Should().StartWith("Give a reason");
        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Cy", "cy@example.com", new string('x', 501), false))
            .Refusal.Should().StartWith("Keep the reason under");
        await Provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default);
    }

    [HumansFact]
    public async Task Rename_ClassPricedToOtherPerson_IsRefused()
    {
        Grants.GetActiveGrantsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);
        var ticket = await PaidAdultAsync();
        var buyer = await Users.GetUserInfoAsync(BuyerId);
        Users.GetByEmailOrAlternateAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(buyer);

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Cy", "cy@example.com", "Asked nicely", false))
            .Refusal.Should().StartWith("Only a full price ticket");
        ticket.HolderUserId.Should().Be(BuyerId);
        await Provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default);

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Ana María García", "ana@example.com", "Typo in the legal name", false))
            .Refusal.Should().BeNull();
        ticket.HolderName.Should().Be("Ana María García");
        Repo.Orders.Single(o => o.Id == ticket.OrderId).Lines.Single(l => l.Kind == OrderLineKind.Ticket)
            .HolderName.Should().Be("Ana María García");
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketRenamed, Arg.Any<string>(), ticket.OrderId,
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);
    }

    [HumansFact]
    public async Task Void_OfferedTicket_LeavesQueue()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var adult = await OfferedTicketAsync(Buy() with { Children = [new("Kid García", null)] });
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Duplicate order", 0, Guid.NewGuid())).Refusal.Should().BeNull();

        adult.State.Should().Be(TicketCheckoutTicketState.Void);
        adult.VoidReason.Should().Be("Duplicate order");
        child.State.Should().Be(TicketCheckoutTicketState.Void);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Withdrawn);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketVoided, Arg.Any<string>(), adult.OrderId,
            Arg.Is<string>(d => d.Contains("withdrawing its resale offer", StringComparison.Ordinal)), AdminId,
            BuyerId, AuditSubjectTypes.User);
        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Again", 0, Guid.NewGuid())).Succeeded.Should().BeFalse();
    }

    [HumansFact]
    public async Task Void_BuyerPayingForOffer_IsRefused()
    {
        var adult = await OfferedTicketAsync();
        Repo.Offers.Single().State = TicketResaleOfferState.Reserved;

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Fraud", 0, Guid.NewGuid())).Succeeded.Should().BeFalse();
        adult.State.Should().Be(TicketCheckoutTicketState.Offered);
    }

    [HumansFact]
    public async Task Companion_SecondForAdult_IsRefused()
    {
        var adult = await PaidAdultAsync();
        Delivery.ClearReceivedCalls();

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Wheelchair user", false)).Refusal.Should().BeNull();

        var companion = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion);
        companion.ParentTicketId.Should().Be(adult.Id);
        companion.PricePaidMinor.Should().Be(0);
        companion.HolderUserId.Should().BeNull();
        var order = Repo.Orders.Single(o => o.Id == companion.OrderId);
        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        order.TotalMinor.Should().Be(0);
        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());
        order.BuyerUserId.Should().Be(BuyerId);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCompanionIssued, Arg.Any<string>(), order.Id,
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Second Helper", null, "Again", false)).Succeeded.Should().BeFalse();
    }

    [HumansFact]
    public async Task Void_ChildOfQueuedAdult_IsRefused()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        await OfferedTicketAsync(Buy() with { Children = [new("Kid García", null)] });
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);

        (await Service.As(Caller, AdminId).VoidTicketAsync(child.Id, "Not coming", 0, Guid.NewGuid()))
            .Refusal.Should().StartWith("The adult's ticket is in the resale queue");
        child.State.Should().Be(TicketCheckoutTicketState.Valid);
    }

    [HumansFact]
    public async Task Resale_AdultResells_VoidsCompanion()
    {
        var adult = await PaidAdultAsync();
        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Wheelchair user", false)).Refusal.Should().BeNull();
        var companion = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion);
        (await Service.OfferForResaleAsync(adult.Id, BuyerId)).Refusal.Should().BeNull();
        Ticketing.Mode = TicketSalesMode.ResaleOnly;

        await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        adult.State.Should().Be(TicketCheckoutTicketState.Resold);
        companion.State.Should().Be(TicketCheckoutTicketState.Void);
        Repo.Events.Should().Contain(e => e.OrderId == companion.OrderId && e.Kind == TicketCheckoutOrderEventKind.Voided);
    }

    [HumansFact]
    public async Task Companion_AlreadyHoldsTicket_IsRefused()
    {
        var adult = await PaidAdultAsync();
        UserEmails.FindByAddressAsync("ana@example.com", true, true, Arg.Any<CancellationToken>())
            .Returns([Row(BuyerId, verified: true)]);

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Ana", "ana@example.com", "Helper", false))
            .Refusal.Should().Be("That person already holds a ticket for this event.");
    }

    [HumansFact]
    public async Task Companion_AmbiguousEmail_IsRefused()
    {
        var adult = await PaidAdultAsync();
        UserEmails.FindByAddressAsync("bo@example.com", true, true, Arg.Any<CancellationToken>())
            .Returns([Row(Guid.NewGuid(), verified: true), Row(Guid.NewGuid(), verified: true)]);

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Bo", "bo@example.com", "Helper", false))
            .Refusal.Should().StartWith("That email cannot take the ticket: the address is verified on more than one account");
        Repo.Tickets.Should().NotContain(t => t.Kind == TicketHolderKind.Companion);
    }

    [HumansFact]
    public async Task Companion_AtCapacity_IsRefused()
    {
        var adult = await PaidAdultAsync();
        Ticketing.Capacity = 1;

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Wheelchair user", false))
            .Refusal.Should().Contain("capacity");
        Repo.Tickets.Should().ContainSingle();
    }

    [HumansFact]
    public async Task CompanionRequest_EventSellsNone_IsRefused()
    {
        var adult = await PaidAdultAsync();
        Human("helper@example.com", "Helper", "Ruiz");
        Ticketing.Switches = new TicketingSwitches { CompanionTickets = false };

        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Wheelchair user"))
            .Refusal.Should().Be("Tickets_Companion_NotAllowed");
        Repo.CompanionRequests.Should().BeEmpty();
    }

    [HumansFact]
    public async Task CompanionRequest_Approved_IssuesToAccount()
    {
        var adult = await PaidAdultAsync();
        var helper = Human("helper@example.com", "Helper", "Ruiz");
        Delivery.ClearReceivedCalls();

        (await Service.RequestCompanionAsync(adult.Id, BuyerId, " HELPER@example.com ", " Wheelchair user "))
            .Refusal.Should().BeNull();
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Again"))
            .Refusal.Should().Be("Tickets_Companion_NotAllowed");
        var request = Repo.CompanionRequests.Single();
        request.State.Should().Be(TicketCompanionRequestState.Pending);
        request.CompanionUserId.Should().Be(helper);
        request.Note.Should().Be("Wheelchair user");
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.CompanionRequested)
            .And.NotContain(e => e.Detail.Contains("Wheelchair"));
        Repo.Tickets.Should().NotContain(t => t.Kind == TicketHolderKind.Companion);

        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: true, null)).Refusal.Should().BeNull();

        var companion = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Companion);
        companion.HolderUserId.Should().Be(helper);
        companion.HolderName.Should().Be("Helper Ruiz");
        companion.ParentTicketId.Should().Be(adult.Id);
        companion.PricePaidMinor.Should().Be(0);
        request.State.Should().Be(TicketCompanionRequestState.Approved);
        request.CompanionTicketId.Should().Be(companion.Id);
        request.DecidedByUserId.Should().Be(AdminId);
        await Provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default);
        await Delivery.Received(1).TicketsIssuedAsync(companion.OrderId, Arg.Any<CancellationToken>());
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCompanionRequestDecided, Arg.Any<string>(), request.Id,
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "A second one"))
            .Refusal.Should().Be("Tickets_Companion_NotAllowed");
        (await Service.StartCheckoutAsync(Buy(forSelf: false, others: ["helper@example.com"]), OtherBuyerId))
            .Refusal.Should().Be("Tickets_Buy_OtherHolds");
    }

    [HumansFact]
    public async Task CompanionRequest_OthersTicketOrNoNote_IsRefused()
    {
        var adult = await PaidAdultAsync();
        Human("helper@example.com", "Helper", "Ruiz");
        Human("noname@example.com", "", "", u => { u.FirstName = ""; u.LastName = ""; });
        UserEmails.FindByAddressAsync("ana@example.com", true, true, Arg.Any<CancellationToken>()).Returns([Row(BuyerId, verified: true)]);

        (await Service.RequestCompanionAsync(adult.Id, OtherBuyerId, "helper@example.com", "Help"))
            .Refusal.Should().Be("Tickets_Resale_NotFound");
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "  "))
            .Refusal.Should().Be("Tickets_Companion_NoteRequired");
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "nobody@example.com", "Help"))
            .Refusal.Should().Be("Tickets_Companion_NotFound");
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "ana@example.com", "Help"))
            .Refusal.Should().Be("Tickets_Companion_IsYou");
        (await Service.RequestCompanionAsync(adult.Id, BuyerId, "noname@example.com", "Help"))
            .Refusal.Should().Be("Tickets_Companion_NeedsName");
        Repo.CompanionRequests.Should().BeEmpty();
    }

    [HumansFact]
    public async Task CompanionDecline_NoNote_IsRefused()
    {
        var adult = await PaidAdultAsync();
        Human("helper@example.com", "Helper", "Ruiz");
        await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Help");
        var request = Repo.CompanionRequests.Single();

        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: false, " ")).Succeeded.Should().BeFalse();
        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: false, "Not eligible")).Refusal.Should().BeNull();
        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: true, null)).Succeeded.Should().BeFalse();

        request.State.Should().Be(TicketCompanionRequestState.Declined);
        request.DecisionNote.Should().Be("Not eligible");
        Repo.Tickets.Should().NotContain(t => t.Kind == TicketHolderKind.Companion);
        var held = (await Service.GetHeldTicketsAsync(BuyerId)).Single(t => t.Ticket.Id == adult.Id);
        held.CompanionRequest!.DecisionNote.Should().Be("Not eligible");
        held.CanAskCompanion.Should().BeTrue();
    }

    [HumansFact]
    public async Task CompanionApproval_WithdrawnRequest_IsRefused()
    {
        var adult = await PaidAdultAsync();
        var helper = Human("helper@example.com", "Helper", "Ruiz");
        await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Help");
        var request = Repo.CompanionRequests.Single();
        await BuyPaidOrderAsync(Buy(), helper);

        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: true, null))
            .Refusal.Should().StartWith("The companion now holds a ticket");
        request.State.Should().Be(TicketCompanionRequestState.Pending);

        (await Service.WithdrawCompanionRequestAsync(adult.Id, BuyerId)).Refusal.Should().BeNull();
        (await Service.WithdrawCompanionRequestAsync(adult.Id, BuyerId)).Refusal.Should().Be("Tickets_Companion_NothingPending");
        (await Service.As(Caller, AdminId).DecideCompanionRequestAsync(request.Id, approve: false, "Late")).Succeeded.Should().BeFalse();
        request.State.Should().Be(TicketCompanionRequestState.Withdrawn);
    }

    [HumansFact]
    public async Task CompanionRequest_TicketMoves_StaysWithPreviousHolder()
    {
        var adult = await PaidAdultAsync();
        Human("helper@example.com", "Helper", "Ruiz");
        await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Help");
        var newHolder = Guid.NewGuid();
        Provisioning.FindOrCreateUserByEmailAsync("cy@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(newHolder, Created: true));

        (await Service.As(Caller, AdminId).RenameTicketAsync(adult.Id, "Cy", "cy@example.com", "Agreed", false)).Refusal.Should().BeNull();

        Repo.CompanionRequests.Single().State.Should().Be(TicketCompanionRequestState.Withdrawn);
        var held = (await Service.GetHeldTicketsAsync(newHolder)).Single();
        held.CompanionRequest.Should().BeNull();
        held.CanAskCompanion.Should().BeTrue();
    }

    [HumansFact]
    public async Task Erasure_PendingCompanionRequest_IsWithdrawn()
    {
        var adult = await PaidAdultAsync();
        var helper = Human("helper@example.com", "Helper", "Ruiz");
        await Service.RequestCompanionAsync(adult.Id, BuyerId, "helper@example.com", "Uses a wheelchair");

        async Task<string> ExportAsync(Guid userId) => System.Text.Json.JsonSerializer.Serialize(
            (await Service.ContributeForUserAsync(userId, CancellationToken.None)).Select(slice => slice.Data));
        (await ExportAsync(helper)).Should().Contain(Repo.CompanionRequests.Single().Id.ToString()).And.NotContain("wheelchair");
        (await ExportAsync(BuyerId)).Should().Contain("Uses a wheelchair");

        await Service.EraseForUserAsync(helper, CancellationToken.None);

        Repo.CompanionRequests.Single().State.Should().Be(TicketCompanionRequestState.Withdrawn);
    }

    [HumansFact]
    public async Task LapsedHold_LatePayment_IssuesFlaggedTickets()
    {
        var offerTicket = await OfferedTicketAsync();
        var started = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);
        var order = Repo.Orders.Single(o => o.Id == started.OrderId);
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));

        Clock.Advance(Duration.FromHours(2));
        await Service.ReconcileOpenOrdersAsync();

        await Platform.Received(1).CancelAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>());
        order.State.Should().Be(TicketCheckoutOrderState.Expired);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);

        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 100, "ideal", Clock.GetCurrentInstant()));
        await Service.PlatformOrderChangedAsync("test", order.PlatformOrderId!);

        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        Repo.Tickets.Should().Contain(t => t.OrderId == order.Id && t.HolderUserId == OtherBuyerId);
        offerTicket.State.Should().Be(TicketCheckoutTicketState.Resold);
        Repo.Events.Should().Contain(e => e.OrderId == order.Id && e.Detail.Contains("after the order was Expired"));
    }

    [HumansFact]
    public async Task LatePayment_OfferSoldElsewhere_LeavesSale()
    {
        var offerTicket = await OfferedTicketAsync();
        var first = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);
        var late = Repo.Orders.Single(o => o.Id == first.OrderId);
        Platform.GetStatusAsync(late.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Expired, null, null, null));
        await Service.PlatformOrderChangedAsync("test", late.PlatformOrderId!);
        var thirdId = Guid.NewGuid();
        var third = new User { Id = thirdId, BurnerName = "Kite", FirstName = "Cy", LastName = "Doe" };
        Users.GetUserInfoAsync(thirdId, Arg.Any<CancellationToken>()).Returns(UserInfo.Create(third, [], [], UserFixtures.Profile()).WithEmail("cy@example.com"));
        var winner = await Service.StartCheckoutAsync(Buy(), thirdId);
        Repo.Offers.Single().ReservedByOrderId.Should().Be(winner.OrderId);

        Platform.GetStatusAsync(late.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, null, "card", Now));
        await Service.PlatformOrderChangedAsync("test", late.PlatformOrderId!);

        late.State.Should().Be(TicketCheckoutOrderState.Paid);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Reserved);
        offerTicket.State.Should().Be(TicketCheckoutTicketState.Offered);
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefundAsync_CancellationDuringAttempt_FinishesRefund(bool replay)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        using var caller = new CancellationTokenSource();
        if (replay)
        {
            foreach (var id in new[] { "re_first", "re_second" })
            {
                var refund = new TicketCheckoutRefund
                {
                    Id = Guid.NewGuid(),
                    OrderId = order.Id,
                    AmountMinor = 5000,
                    Reason = "Returned",
                    State = RefundState.Pending,
                    PlatformRefundId = id,
                    CreatedAt = Now,
                };
                Repo.Refunds.Add((refund.Id, refund));
            }
        }
        Repo.Events.Clear();
        Platform.ClearReceivedCalls();
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            caller.Cancel();
            call.ArgAt<CancellationToken>(1).ThrowIfCancellationRequested();
            return new RefundResult(RefundState.Succeeded, "re_first", null);
        });

        if (replay)
        {
            var refresh = () => Service.PlatformOrderChangedAsync("test", order.PlatformOrderId!, caller.Token);
            await refresh.Should().ThrowAsync<OperationCanceledException>();
            Repo.Refunds[1].Refund.State.Should().Be(RefundState.Pending);
            await Platform.Received(1).GetStatusAsync(order.PlatformOrderId!, caller.Token);
        }
        else
        {
            (await Service.As(Caller, BuyerId).RefundAsync(order.Id, 5000, "Returned", Guid.NewGuid(), caller.Token)).Succeeded.Should().BeTrue();
            await Platform.Received(1).GetStatusAsync(order.PlatformOrderId!, CancellationToken.None);
        }

        Repo.Refunds[0].Refund.State.Should().Be(RefundState.Succeeded);
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.RefundSettled);
        await Platform.Received(1).RefundAsync(Arg.Any<RefundRequest>(), CancellationToken.None);
        Platform.ReceivedCalls().Count(call => string.Equals(call.GetMethodInfo().Name,
            nameof(ITicketingPlatform.RefundAsync), StringComparison.Ordinal)).Should().Be(1);
    }

    [HumansFact]
    public async Task PendingRefund_PlatformSaysFailed_FreesAmount()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Pending, "re_p", null));
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 10000, "first", Guid.NewGuid());
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "second", Guid.NewGuid());
        Repo.Refunds.Select(r => r.Refund.State).Should().AllBeEquivalentTo(RefundState.Pending);

        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: 10000, RefundFailed: true));
        Platform.RefundAsync(Arg.Is<RefundRequest>(r => r.AmountMinor == 10000), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_p", null));
        Platform.RefundAsync(Arg.Is<RefundRequest>(r => r.AmountMinor == 5000), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, "re_p", "bank refused"));
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Select(r => r.Refund.State).Should().Equal(RefundState.Succeeded, RefundState.Failed);
        (await Service.GetOrderDetailAsync(order.Id))!.RefundableMinor.Should().Be(12500);
        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutRefunded, order.Id, "Succeeded per test");
        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutRefunded, order.Id, "Failed per test");
    }

    [HumansFact]
    public async Task DashboardRefund_FoundByReconcile_IsAudited()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: 5000));

        await Service.RefreshOrderAsync(order.Id);
        await Service.RefreshOrderAsync(order.Id);

        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutRefunded, order.Id, "refunded in total");
    }

    [HumansTheory]
    [InlineData(false, "Succeeded")]
    [InlineData(false, "Pending")]
    [InlineData(false, "ManualRequired")]
    [InlineData(true, "Succeeded")]
    public async Task OwnRefund_PlatformReportsTotal_IsNotTakenForDashboards(bool afterDashboardRefund, string answer)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var total = 0;
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(_ => new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: total));
        if (afterDashboardRefund)
        {
            total = 1000;
            Clock.Advance(Duration.FromHours(1));
            await Service.RefreshOrderAsync(order.Id);
        }
        Audit.ClearReceivedCalls();
        Clock.Advance(Duration.FromHours(1));
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(Enum.Parse<RefundState>(answer), "re_1", null));
        total += 5000;

        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "can't come", Guid.NewGuid());

        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketCheckoutRefunded, Arg.Any<string>(), order.Id,
            Arg.Is<string>(d => d.Contains("refunded in total", StringComparison.Ordinal)), Arg.Any<string>());
    }

    [HumansFact]
    public async Task DashboardRefund_PendingRefund_IsNotSettled()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Pending, "re_ours", null));
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "ours", Guid.NewGuid());

        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: 5000));
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Single().Refund.State.Should().Be(RefundState.Pending);
    }

    [HumansFact]
    public async Task DashboardRefund_UnansweredRefund_IsNotSettled()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: 5000));
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns<RefundResult>(_ => throw new TicketingPlatformException("timeout"));

        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "ours", Guid.NewGuid());
        await Service.RefreshOrderAsync(order.Id);

        Repo.Refunds.Single().Refund.State.Should().Be(RefundState.Pending);
    }

    [HumansFact]
    public async Task Chargeback_Open_BlocksResale()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, ChargedBackMinor: 25000));
        await Service.RefreshOrderAsync(order.Id);
        var ticket = Repo.Tickets.Single(t => t.OrderId == order.Id);

        (await Service.GetOrderDetailAsync(order.Id))!.RefundableMinor.Should().Be(0);
        (await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 100, "returned", Guid.NewGuid())).Refusal.Should().Contain("chargeback");
        (await Service.OfferForResaleAsync(ticket.Id, BuyerId)).Refusal.Should().Be("Tickets_Resale_NotOfferable");
        Repo.Offers.Should().BeEmpty();
    }

    [HumansFact]
    public async Task PendingPayment_TwoWeeks_TellsTeamOnce()
    {
        var started = await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Processing, null, null, null));
        await Service.ReconcileOpenOrdersAsync();
        Clock.Advance(Duration.FromDays(15));

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(),
            started.OrderId!.Value, Arg.Is<string>(d => d.StartsWith("Payment on its way", StringComparison.Ordinal)), Arg.Any<string>());
    }

    [HumansFact]
    public async Task PendingPayment_PastExpiry_HoldsTicket()
    {
        var started = await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Processing, null, null, null));
        Clock.Advance(Duration.FromDays(2));

        await Service.ReconcileOpenOrdersAsync();

        var order = Repo.Orders.Single();
        order.State.Should().Be(TicketCheckoutOrderState.Processing);
        await Platform.DidNotReceive().CancelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        var page = (await Service.GetBuyPagesAsync(BuyerId)).Single();
        page.AlreadyHoldsTicket.Should().BeTrue();
        page.OpenOrder.Should().BeNull();
        (await Service.CancelAsync(started.OrderId!.Value, BuyerId)).Refusal.Should().Be("Tickets_Buy_PaymentProcessing");
        Audit.ReceivedCalls().Should().NotContain(c => Equals(c.GetArguments()[0], TicketsAuditActions.TicketCheckoutClosed));

        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 30, "sepa_debit", Now + Duration.FromDays(2)));
        await Service.ReconcileOpenOrdersAsync();
        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        Repo.Tickets.Should().ContainSingle();
    }

    [HumansFact]
    public async Task BankDebit_FailsAfterProcessing_ReleasesHold()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Processing, null, null, null));
        await Service.ReconcileOpenOrdersAsync();
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Failed, null, null, null));

        await Service.ReconcileOpenOrdersAsync();

        Repo.Orders.Single().State.Should().Be(TicketCheckoutOrderState.Failed);
        (await Service.GetBuyPagesAsync(BuyerId)).Single().AlreadyHoldsTicket.Should().BeFalse();
    }

    [HumansFact]
    public async Task Chargeback_Opened_TellsTeamOnce()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, ChargedBackMinor: 25000));

        await Service.ReconcileOpenOrdersAsync();
        await Service.RefreshOrderAsync(order.Id);
        order.ChargedBackMinor.Should().Be(25000);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now));
        await Service.RefreshOrderAsync(order.Id);

        await Audit.Received(2).LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(), order.Id,
            Arg.Any<string>(), Arg.Any<string>());
        Repo.Tickets.Should().OnlyContain(t => t.State == TicketCheckoutTicketState.Valid);
    }

    [HumansFact]
    public async Task Erasure_PlatformFails_LeavesAllForRetry()
    {
        await BuyPaidOrderAsync(Buy(), BuyerId);
        await Service.EraseForUserAsync(BuyerId, CancellationToken.None);
        await Platform.Received(1).ErasePersonalDataAsync("cs_1", "ana@example.com", Arg.Any<CancellationToken>());

        Platform.ErasePersonalDataAsync(default!, default!).ReturnsForAnyArgs(_ => throw new TicketingPlatformException("down"));
        var act = () => Service.EraseForUserAsync(BuyerId, CancellationToken.None);
        await act.Should().ThrowAsync<TicketingPlatformException>();
        Repo.Erased.Should().Be(1);
    }

    [HumansFact]
    public async Task Resale_ClassPriceBuyer_TakesFreshStock()
    {
        await OfferedTicketAsync();
        Ticketing.Mode = TicketSalesMode.Open;
        Grants.GetActiveGrantsAsync(OtherBuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);

        var fresh = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);

        var line = Repo.Orders.Single(o => o.Id == fresh.OrderId).Lines.Single();
        line.ResaleOfferId.Should().BeNull();
        line.AmountMinor.Should().Be(12500);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Open);
    }

    [HumansFact]
    public async Task ResaleOnly_AnyBuyer_PaysPublicPrice()
    {
        var old = await OfferedTicketAsync();
        Grants.GetActiveGrantsAsync(OtherBuyerId, Arg.Any<CancellationToken>())
            .Returns([
                new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now),
                new ActiveGrantInfo(DiscountProgram, Event.Id, Now),
            ]);
        (await Service.GetBuyPagesAsync(OtherBuyerId)).Single().OwnPrice!.AmountMinor.Should().Be(17500);

        var order = await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        var line = order.Lines.Single();
        line.ResaleOfferId.Should().NotBeNull();
        line.AmountMinor.Should().Be(17500);
        line.ClassLabel.Should().BeNull();
        await RefundBatchAsync();
        var refunded = Repo.Refunds.Single().Refund.AmountMinor;
        refunded.Should().Be(old.PricePaidMinor);
        refunded.Should().BeLessThanOrEqualTo(line.AmountMinor + line.DiscountsMinor);
    }

    [HumansFact]
    public async Task PaidClaim_Lost_IssuesNothing()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        Repo.ClaimedPaid.Add(Repo.Orders.Single().Id);

        await PayAsync("cs_1");

        Repo.Tickets.Should().BeEmpty();
        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);
    }

    [HumansFact]
    public async Task Reconcile_PaidOrderNoTickets_IssuesThem()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Repo.Tickets.Clear();

        await Service.ReconcileOpenOrdersAsync();

        Repo.Tickets.Should().ContainSingle(t => t.OrderId == order.Id && t.HolderUserId == BuyerId);
        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutPaid, order.Id, "stopped halfway");
    }

    [HumansFact]
    public async Task PaidOrder_IssuingFails_KeepsPaymentAudited()
    {
        var orderId = (await Service.StartCheckoutAsync(Buy(), BuyerId)).OrderId!.Value;
        Repo.AddTicketsThrows = true;

        var pay = () => PayAsync("cs_1");

        await pay.Should().ThrowAsync<InvalidOperationException>();
        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutPaid, orderId, "reports the order Paid");
    }

    [HumansFact]
    public async Task ReconcileOpenOrdersAsync_NeverReachedPlatform_AuditsExpiry()
    {
        Platform.CreateOrderAsync(Arg.Any<PlatformOrderRequest>(), Arg.Any<CancellationToken>())
            .Returns<PlatformOrderSession>(_ => throw new TicketingPlatformException("down"));
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        var order = Repo.Orders.Single();
        order.State = TicketCheckoutOrderState.Created;
        Clock.Advance(Duration.FromHours(2));

        await Service.ReconcileOpenOrdersAsync();

        order.State.Should().Be(TicketCheckoutOrderState.Expired);
        await AssertJobAuditedAsync(TicketsAuditActions.TicketCheckoutClosed, order.Id, "never reached the platform");
    }

    private Task AssertJobAuditedAsync(AuditActionDefinition action, Guid orderId, string detail) =>
        Audit.Received(1).LogAsync(action, "TicketCheckoutOrder", orderId,
            Arg.Is<string>(d => d.Contains(detail, StringComparison.Ordinal)), "TicketCheckout");

    [HumansFact]
    public async Task PlatformOrderChangedAsync_DonationPaid_QueuesReceiptOnce()
    {
        var order = await BuyPaidOrderAsync(Buy(forSelf: false, donation: 5000), BuyerId);

        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        Repo.Tickets.Should().BeEmpty();
        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());
        await Service.PlatformOrderChangedAsync("test", order.PlatformOrderId!);
        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReconcileOpenOrdersAsync_DonationReceiptMissing_Requeues(bool initialQueueFails)
    {
        if (initialQueueFails)
            Delivery.TicketsIssuedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(_ => throw new InvalidOperationException("Queue unavailable"));
        var order = await BuyPaidOrderAsync(Buy(forSelf: false, donation: 5000), BuyerId);
        order.State.Should().Be(TicketCheckoutOrderState.Paid);
        Repo.Tickets.Should().BeEmpty();
        Delivery.TicketsIssuedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Delivery.ClearReceivedCalls();

        await Service.ReconcileOpenOrdersAsync();
        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);
        Clock.Advance(Duration.FromMinutes(31));
        await Service.ReconcileOpenOrdersAsync();

        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());
        await Service.RecordDeliveryAsync(order.Id, TicketCheckoutOrderEventKind.TicketsEmailed, "receipt sent", null);
        Delivery.ClearReceivedCalls();
        await Service.ReconcileOpenOrdersAsync();
        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);
    }

    [HumansFact]
    public async Task ReconcileOpenOrdersAsync_OldDonation_DoesNotRequeue()
    {
        await BuyPaidOrderAsync(Buy(forSelf: false, donation: 5000), BuyerId);
        Delivery.ClearReceivedCalls();
        Clock.Advance(Duration.FromDays(8));

        await Service.ReconcileOpenOrdersAsync();

        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);
    }

    [HumansFact]
    public async Task Reconcile_NoEmailRecorded_RedeliversTickets()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Delivery.ClearReceivedCalls();

        await Service.ReconcileOpenOrdersAsync();
        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);

        Clock.Advance(Duration.FromMinutes(31));
        await Service.ReconcileOpenOrdersAsync();
        await Delivery.Received(1).TicketsIssuedAsync(order.Id, Arg.Any<CancellationToken>());

        await Service.RecordDeliveryAsync(order.Id, TicketCheckoutOrderEventKind.TicketsEmailed, "sent", null);
        Delivery.ClearReceivedCalls();
        await Service.ReconcileOpenOrdersAsync();
        await Delivery.DidNotReceiveWithAnyArgs().TicketsIssuedAsync(default);
    }

    [HumansFact]
    public async Task ResaleRefund_CannotStart_IsRecordedFailed()
    {
        var old = await OfferedTicketAsync();
        (await Service.As(Caller, Guid.NewGuid()).RefundAsync(old.OrderId, 22500, "already refunded", Guid.NewGuid())).Succeeded.Should().BeTrue();

        await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        await RefundBatchAsync();

        var offer = Repo.Offers.Single();
        offer.RefundId.Should().Be(offer.Id);
        var failed = Repo.Refunds.Single(r => r.RefundId == offer.Id).Refund;
        failed.State.Should().Be(RefundState.Failed);
        failed.AmountMinor.Should().Be(22500);
        Repo.Events.Should().Contain(e => e.OrderId == old.OrderId && e.Detail.Contains("refund it by hand", StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task ResaleRefund_CallThrew_RetriesSameId()
    {
        await OfferedTicketAsync();
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns<RefundResult>(_ => throw new TicketingPlatformException("timeout"));

        await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        await RefundBatchAsync();

        var offer = Repo.Offers.Single();
        var refund = Repo.Refunds.Single().Refund;
        refund.Id.Should().Be(offer.Id);
        refund.State.Should().Be(RefundState.Pending);

        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_9", null));
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Should().ContainSingle();
        refund.State.Should().Be(RefundState.Succeeded);
        await Platform.Received(2).RefundAsync(
            Arg.Is<RefundRequest>(r => r.RefundId == offer.Id && r.PlatformOrderId == "cs_1"), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Refund_CallThrows_StaysPending()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns<RefundResult>(_ => throw new TicketingPlatformException("timeout"));

        (await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 10000, "timeout", Guid.NewGuid())).Succeeded.Should().BeTrue();

        Repo.Refunds.Single().Refund.State.Should().Be(RefundState.Pending);
        (await Service.GetOrderDetailAsync(order.Id))!.RefundableMinor.Should().Be(12500);
        var rows = Repo.Events.Count;
        await Service.ReconcileOpenOrdersAsync();
        Repo.Events.Should().HaveCount(rows, "a resend that changes nothing adds no rows");

        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_5", null));
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Single().Refund.State.Should().Be(RefundState.Succeeded);
        await Platform.Received(3).RefundAsync(
            Arg.Is<RefundRequest>(r => r.RefundId == Repo.Refunds[0].RefundId), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Refund_EarlierFailed_LeavesLaterPending()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, RefundedMinor: 0, RefundFailed: true));
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, "re_a", "bank refused"));
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 10000, "first", Guid.NewGuid());
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Pending, "re_b", null));

        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "second", Guid.NewGuid());
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Select(r => r.Refund.State).Should().Equal(RefundState.Failed, RefundState.Pending);

        var second = Repo.Refunds[1].RefundId;
        Platform.RefundAsync(Arg.Is<RefundRequest>(r => r.RefundId == second), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, "re_b", "bank refused"));
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds[1].Refund.State.Should().Be(RefundState.Failed);
    }

    [HumansFact]
    public async Task Invitation_EleventhPerson_IsRefused()
    {
        var old = await OfferedTicketAsync();
        var link = new Uri("https://h.example/r/");

        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["a@example.com", "b@example.com"], link, "en")).Refusal.Should().BeNull();
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["A@example.com"], link, "en")).Refusal.Should().Be("Tickets_Resale_InviteAlready");
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["b@example.com", "c@example.com"], link, "en")).Refusal.Should().BeNull();
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["not an email"], link, "en")).Refusal.Should().Be("Tickets_Resale_InviteEmailInvalid");
        Repo.Offers.Single().Invites.Select(i => i.Email).Should().Equal("a@example.com", "b@example.com", "c@example.com");
        Repo.Offers.Single().Invites.Select(i => i.TokenHash).Should().OnlyHaveUniqueItems();
        await Email.Received(3).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());

        (await Service.InviteBuyersAsync(old.Id, BuyerId, [.. Enumerable.Range(0, 8).Select(i => $"d{i}@example.com")], link, "en"))
            .Refusal.Should().Be("Tickets_Resale_InviteLimit");
        (await Service.InviteBuyersAsync(old.Id, BuyerId, [.. Enumerable.Range(0, 7).Select(i => $"d{i}@example.com")], link, "en"))
            .Refusal.Should().BeNull();

        (await Service.WithdrawOfferAsync(old.Id, BuyerId)).Refusal.Should().BeNull();
        (await Service.OfferForResaleAsync(old.Id, BuyerId)).Refusal.Should().BeNull();
        (await Service.InviteBuyersAsync(old.Id, BuyerId, ["e@example.com"], link, "en")).Refusal.Should().Be("Tickets_Resale_InviteLimit");
    }

    [HumansFact]
    public async Task Erasure_Holder_VoidsChildren()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);

        await Service.EraseForUserAsync(BuyerId, CancellationToken.None);

        Repo.Tickets.Should().OnlyContain(t => t.State == TicketCheckoutTicketState.Void);
        Repo.ErasedAddresses.Should().Contain("ana@example.com");
    }

    [HumansFact]
    public async Task Export_BoughtFor_HidesWhoPaid()
    {
        var katie = Human("katie@example.com", "Katie", "Jones");
        await Service.StartCheckoutAsync(Buy(vip: 100000, others: ["katie@example.com"]), BuyerId);
        await PayAsync("cs_1");

        var json = System.Text.Json.JsonSerializer.Serialize(
            (await Service.ContributeForUserAsync(katie, CancellationToken.None)).Select(slice => slice.Data));

        json.Should().Contain("Katie Jones").And.NotContain("ana@example.com").And.NotContain("Ana García");
    }

    [HumansFact]
    public async Task SellOut_ClassPriceBuyer_PaysPublicPrice()
    {
        await OfferedTicketAsync();
        Ticketing.Mode = TicketSalesMode.Open;
        Ticketing.Capacity = 1;
        Grants.GetActiveGrantsAsync(OtherBuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);

        var result = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);

        result.Refusal.Should().BeNull();
        var line = Repo.Orders.Single(o => o.Id == result.OrderId).Lines.Single();
        line.ResaleOfferId.Should().Be(Repo.Offers.Single().Id);
        line.AmountMinor.Should().Be(22500);
    }

    [HumansFact]
    public async Task SellOut_BuyPage_ShowsResalePrice()
    {
        await OfferedTicketAsync();
        Ticketing.Mode = TicketSalesMode.Open;
        Ticketing.Capacity = 1;
        Grants.GetActiveGrantsAsync(OtherBuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);

        (await Service.GetBuyPagesAsync(OtherBuyerId)).Single().OwnPrice!.AmountMinor.Should().Be(22500);
    }

    [HumansTheory]
    [InlineData(OrderRead.Buyer, PlatformOrderState.Pending)]
    [InlineData(OrderRead.Holder, PlatformOrderState.Pending)]
    [InlineData(OrderRead.Admin, PlatformOrderState.Pending)]
    [InlineData(OrderRead.Buyer, PlatformOrderState.Expired)]
    [InlineData(OrderRead.Holder, PlatformOrderState.Expired)]
    [InlineData(OrderRead.Admin, PlatformOrderState.Expired)]
    [InlineData(OrderRead.Buyer, PlatformOrderState.Failed)]
    [InlineData(OrderRead.Holder, PlatformOrderState.Failed)]
    [InlineData(OrderRead.Admin, PlatformOrderState.Failed)]
    public async Task RefreshOrderAsync_UnconfirmedClosure_KeepsReservation(OrderRead reader, PlatformOrderState state)
    {
        var offered = await OfferedTicketAsync();
        var started = await Service.StartCheckoutAsync(Buy(), OtherBuyerId);
        var order = Repo.Orders.Single(o => o.Id == started.OrderId);
        order.Lines.Add(new TicketCheckoutOrderLine { Kind = OrderLineKind.Ticket, HolderUserId = BuyerId });
        Clock.Advance(Duration.FromHours(2));
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(state, 50, "card", null));

        await ReadOrderAsync(order, reader, CancellationToken.None);

        await Platform.DidNotReceive().CancelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        order.State.Should().Be(TicketCheckoutOrderState.Pending);
        order.FeeMinor.Should().Be(50);
        Repo.Offers.Single().ReservedByOrderId.Should().Be(order.Id);
        offered.State.Should().Be(TicketCheckoutTicketState.Offered);
    }

    [HumansTheory]
    [InlineData(OrderRead.Buyer)]
    [InlineData(OrderRead.Holder)]
    [InlineData(OrderRead.Admin)]
    public async Task RefreshOrderAsync_PendingRefund_DoesNotReplay(OrderRead reader)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        order.Lines.Add(new TicketCheckoutOrderLine { Kind = OrderLineKind.Ticket, HolderUserId = OtherBuyerId });
        var refund = new TicketCheckoutRefund
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            AmountMinor = 5000,
            Reason = "Returned",
            State = RefundState.Pending,
            PlatformRefundId = "re_pending",
            CreatedAt = Now,
        };
        Repo.Refunds.Add((refund.Id, refund));
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 30, "card", Now, RefundedMinor: 5000));
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Succeeded, "re_pending", null));
        Platform.ClearReceivedCalls();

        await ReadOrderAsync(order, reader, CancellationToken.None);

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        refund.State.Should().Be(RefundState.Pending);
        order.RefundedMinor.Should().Be(5000);
        await Platform.Received(1).GetStatusAsync(order.PlatformOrderId!);
    }

    [HumansFact]
    public async Task ReconcileOpenOrdersAsync_CancellationDuringClose_FinishesClosure()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        var order = Repo.Orders.Single();
        Clock.Advance(Duration.FromHours(2));
        using var caller = new CancellationTokenSource();
        Platform.GetStatusAsync(order.PlatformOrderId!, caller.Token)
            .Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));
        Platform.CancelAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>()).Returns(async call =>
        {
            await caller.CancelAsync();
            call.ArgAt<CancellationToken>(1).ThrowIfCancellationRequested();
        });

        await Service.ReconcileOpenOrdersAsync(caller.Token);

        await Platform.Received(1).CancelAsync(order.PlatformOrderId!, CancellationToken.None);
        order.State.Should().Be(TicketCheckoutOrderState.Expired);
        Repo.Events.Should().Contain(e => e.OrderId == order.Id && e.Kind == TicketCheckoutOrderEventKind.StateChanged);
    }

    [HumansFact]
    public async Task ExpiredOrder_CancelNotLanded_StaysOpen()
    {
        await Service.StartCheckoutAsync(Buy(), BuyerId);
        var order = Repo.Orders.Single();
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Expired, null, null, null));
        Platform.CancelAsync("cs_1", Arg.Any<CancellationToken>()).Returns(_ => throw new TicketingPlatformException("down"));

        await Service.ReconcileOpenOrdersAsync();
        order.State.Should().Be(TicketCheckoutOrderState.Pending);

        Platform.CancelAsync("cs_1", Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        await Service.ReconcileOpenOrdersAsync();
        order.State.Should().Be(TicketCheckoutOrderState.Expired);
    }

    [HumansFact]
    public async Task Resale_RepeatedAfterCrash_RetiresOldTicket()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var old = await OfferedTicketAsync(Buy() with { Children = [new("Kid García", null)] });
        await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);
        old.State = TicketCheckoutTicketState.Offered;
        child.State = TicketCheckoutTicketState.Valid;
        Repo.Offers.Single().RefundId = null;

        await Service.ReconcileOpenOrdersAsync();

        old.State.Should().Be(TicketCheckoutTicketState.Resold);
        child.State.Should().Be(TicketCheckoutTicketState.Void);
        Repo.Refunds.Should().BeEmpty("the refund waits for the evening batch");
        await RefundBatchAsync();
        Repo.Refunds.Should().ContainSingle();
    }

    [HumansFact]
    public async Task PendingRefund_FailedWithoutFlag_IsFound()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Pending, "re_x", null));
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 10000, "first", Guid.NewGuid());
        await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "second", Guid.NewGuid());
        var first = Repo.Refunds[0].RefundId;
        Platform.RefundAsync(Arg.Is<RefundRequest>(r => r.RefundId == first), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, "re_x", "bank refused"));

        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Select(r => r.Refund.State).Should().Equal(RefundState.Failed, RefundState.Pending);
    }

    [HumansFact]
    public async Task MyTickets_Children_AreNotOfferable()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);

        var held = await Service.GetHeldTicketsAsync(BuyerId);

        held.Select(h => h.Ticket.Kind).Should().Equal(TicketHolderKind.Adult, TicketHolderKind.Child);
        held[1].CanOffer.Should().BeFalse();
        held[0].HasDependents.Should().BeTrue();
    }

    [HumansTheory]
    [InlineData(498, true)]
    [InlineData(499, false)]
    [InlineData(500, false)]
    public async Task DeliveryDetails_AtStorageLimit_KeepSurrogatePairs(int prefixLength, bool keepEmoji)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var prefix = new string('x', prefixLength);
        var detail = prefix + "😀tail";

        await Service.RecordDeliveryAsync(order.Id, TicketCheckoutOrderEventKind.TicketsEmailed, detail, null);

        var recorded = Repo.Events.Single(e => e.Kind == TicketCheckoutOrderEventKind.TicketsEmailed).Detail;
        var expected = prefix + (keepEmoji ? "😀" : string.Empty);
        string.Equals(recorded, expected, StringComparison.Ordinal).Should().BeTrue();
    }

    [HumansFact]
    public async Task Timeline_DeliverySteps_AreRecorded()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);

        await Service.RecordDeliveryAsync(order.Id, TicketCheckoutOrderEventKind.TicketsEmailed, "sent to ana@example.com", null);
        var act = () => Service.RecordDeliveryAsync(order.Id, TicketCheckoutOrderEventKind.Voided, "no", null);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("kind");
        Repo.Events.Should().ContainSingle(e => e.OrderId == order.Id && e.Kind == TicketCheckoutOrderEventKind.TicketsEmailed);
        order.Reference.Should().HaveLength(8).And.Be(order.Id.ToString("N")[..8].ToUpperInvariant());
    }

    [HumansFact]
    public async Task BuyPage_SignedOut_ShowsPublicPrice()
    {
        Ticketing.PriceRules.Add(new TicketPriceRule { GrantProgramId = Guid.NewGuid(), Kind = TicketPriceRuleKind.Discount, AmountMinor = 9000 });
        var closed = new TicketingSettings
        {
            Id = Guid.NewGuid(),
            EventSettingsId = Event.Id,
            PlatformKey = "test",
            Mode = TicketSalesMode.Closed,
            Waves = [new TicketSalesWave { Name = "Only", EndsOn = new LocalDate(2027, 8, 1), PriceMinor = 1000 }],
        };
        Repo.Settings.Add(closed);

        var sales = await Service.GetPublicSalesAsync();

        sales.Should().ContainSingle().Which.Should().Be(new PublicSale("Nowhere 2027", 22500, ResaleOnly: false) { GateOpeningDate = Event.GateOpeningDate });
    }

    [HumansFact]
    public async Task OfferSale_ChildUsedAtGate_NeverSells()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var old = await OfferedTicketAsync(Buy() with { Children = [new("Kid García", null)] });
        Admitted.Add(Repo.Tickets.Single(t => t.OrderId == old.OrderId && t.Kind == TicketHolderKind.Child).Barcode);

        (await Service.StartCheckoutAsync(Buy(), OtherBuyerId)).Refusal.Should().Be("Tickets_Buy_ResaleOnly");
    }
}
