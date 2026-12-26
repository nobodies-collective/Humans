using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Email.Contracts;
using Humans.Grants.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Controllers;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Users.Contracts;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Tickets.Tests.Services.Checkout;

public sealed class TicketCheckoutServiceTeamToolsTests : CheckoutServiceFixture
{
    [HumansFact]
    public async Task Void_WithRefund_RefundsFirst()
    {
        var adult = await PaidAdultAsync();

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Double charged", 22500, Guid.NewGuid())).Refusal.Should().BeNull();

        adult.State.Should().Be(TicketCheckoutTicketState.Void);
        await Platform.Received(1).RefundAsync(Arg.Is<RefundRequest>(r => r.AmountMinor == 22500), Arg.Any<CancellationToken>());
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.Voided && e.Detail.Contains("225.00 refunded"));
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketVoided, Arg.Any<string>(), adult.OrderId,
            Arg.Is<string>(d => d.Contains("refunding 225.00", StringComparison.Ordinal)), AdminId, BuyerId, AuditSubjectTypes.User);
    }

    [HumansTheory]
    [InlineData(RefundState.Succeeded, 5000, true)]
    [InlineData(RefundState.Failed, 5000, false)]
    [InlineData(RefundState.Succeeded, 4000, false)]
    public async Task Void_SameFormAfterRefund_SendsNoSecondRefund(RefundState earlier, long earlierMinor, bool voids)
    {
        var adult = await PaidAdultAsync();
        var form = Guid.NewGuid();
        await Repo.AddRefundAsync(new TicketCheckoutRefund
        {
            Id = form,
            OrderId = adult.OrderId,
            AmountMinor = earlierMinor,
            Reason = "Stopped before the void",
            State = earlier,
            CreatedAt = Now,
        });

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Double charged", 5000, form)).Succeeded.Should().Be(voids);

        adult.State.Should().Be(voids ? TicketCheckoutTicketState.Void : TicketCheckoutTicketState.Valid);
        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Void_RepeatDeclinedOnResend_KeepsTicket()
    {
        var adult = await PaidAdultAsync();
        var form = Guid.NewGuid();
        await Repo.AddRefundAsync(new TicketCheckoutRefund
        {
            Id = form,
            OrderId = adult.OrderId,
            AmountMinor = 5000,
            Reason = "Never answered",
            State = RefundState.Pending,
            CreatedAt = Now,
        });
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, null, "card expired"));

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Double charged", 5000, form)).Refusal
            .Should().EndWith("Nothing was voided.");

        adult.State.Should().Be(TicketCheckoutTicketState.Valid);
        await Platform.Received(1).RefundAsync(Arg.Is<RefundRequest>(r => r.RefundId == form), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Void_NoRefund_SaysNoMoneyBack()
    {
        var adult = await PaidAdultAsync();

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Fraud", 0, Guid.NewGuid())).Refusal.Should().BeNull();

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.Voided && e.Detail.Contains("no money goes back"));
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutTicketVoided, Arg.Any<string>(), adult.OrderId,
            Arg.Is<string>(d => d.Contains("with no refund", StringComparison.Ordinal)), AdminId, BuyerId, AuditSubjectTypes.User);
    }

    [HumansFact]
    public async Task Void_RefundTurnedDown_KeepsTicket()
    {
        var adult = await PaidAdultAsync();

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Too much", 22501, Guid.NewGuid())).Refusal.Should().EndWith("Nothing was voided.");
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, null, "card expired"));
        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Declined", 22500, Guid.NewGuid())).Refusal
            .Should().Contain("card expired").And.EndWith("Nothing was voided.");

        adult.State.Should().Be(TicketCheckoutTicketState.Valid);
        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketCheckoutTicketVoided, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Restore_VoidedTicket_IsAudited()
    {
        var adult = await PaidAdultAsync();
        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Wrong ticket", 0, Guid.NewGuid());

        (await Service.As(Caller, AdminId).RestoreTicketAsync(adult.Id, "Voided the wrong one")).Refusal.Should().BeNull();

        adult.State.Should().Be(TicketCheckoutTicketState.Valid);
        adult.VoidedAt.Should().BeNull();
        Repo.Events.Should().Contain(e => e.Kind == TicketCheckoutOrderEventKind.Restored && e.ActorUserId == AdminId);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketOverride, Arg.Any<string>(), adult.OrderId,
            Arg.Is<string>(d => d.StartsWith("Override:", StringComparison.Ordinal)), AdminId, BuyerId, AuditSubjectTypes.User);
        (await Service.As(Caller, AdminId).RestoreTicketAsync(adult.Id, "Again")).Refusal.Should().Be("Only a voided ticket can be restored.");
    }

    [HumansFact]
    public async Task Restore_HolderHasOtherTicket_IsRefused()
    {
        var adult = await PaidAdultAsync();
        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Rebought", 0, Guid.NewGuid());
        await BuyPaidOrderAsync(Buy(), BuyerId);

        (await Service.As(Caller, AdminId).RestoreTicketAsync(adult.Id, "Oops")).Refusal
            .Should().Be("The holder already holds another ticket for this event.");
        adult.State.Should().Be(TicketCheckoutTicketState.Void);
    }

    [HumansFact]
    public async Task OverrideRename_ClassPricedTicket_IsAudited()
    {
        Grants.GetActiveGrantsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(LowIncomeProgram, Event.Id, Now)]);
        var ticket = await PaidAdultAsync();
        var newHolder = Guid.NewGuid();
        Provisioning.FindOrCreateUserByEmailAsync("cy@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(newHolder, Created: true));

        (await Service.As(Caller, AdminId).RenameTicketAsync(ticket.Id, "Cy", "cy@example.com", "Board agreed", true))
            .Refusal.Should().BeNull();

        ticket.HolderUserId.Should().Be(newHolder);
        await Audit.Received(2).LogAsync(TicketsAuditActions.TicketOverride, Arg.Any<string>(), ticket.OrderId,
            Arg.Is<string>(d => d.StartsWith("Override:", StringComparison.Ordinal)), AdminId, Arg.Any<Guid?>(), AuditSubjectTypes.User);
    }

    [HumansFact]
    public async Task OverrideCompanion_PastCapacity_IsAudited()
    {
        var adult = await PaidAdultAsync();
        Ticketing.Capacity = 1;

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Carer", false)).Succeeded.Should().BeFalse();
        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Helper Ruiz", null, "Carer", true)).Refusal.Should().BeNull();

        Repo.Tickets.Should().ContainSingle(t => t.Kind == TicketHolderKind.Companion);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketOverride, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);
    }

    [HumansFact]
    public async Task TeamWithdraw_BuyerPaying_IsRefused()
    {
        var adult = await OfferedTicketAsync();
        var offer = Repo.Offers.Single();
        offer.State = TicketResaleOfferState.Reserved;
        (await Service.As(Caller, AdminId).WithdrawOfferForHolderAsync(offer.Id, "Holder asked by phone")).Succeeded.Should().BeFalse();

        offer.State = TicketResaleOfferState.Open;
        (await Service.As(Caller, AdminId).WithdrawOfferForHolderAsync(offer.Id, "Holder asked by phone")).Refusal.Should().BeNull();

        offer.State.Should().Be(TicketResaleOfferState.Withdrawn);
        adult.State.Should().Be(TicketCheckoutTicketState.Valid);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketResaleWithdrawnByTeam, Arg.Any<string>(), adult.OrderId,
            Arg.Any<string>(), AdminId, BuyerId, AuditSubjectTypes.User);
    }

    [HumansFact]
    public async Task CancelEvent_PaidOrders_RefundedOnce()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var first = await BuyPaidOrderAsync(Buy(donation: 1000) with { Children = [new("Kid García", null)] }, BuyerId);
        var second = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        Email.ClearReceivedCalls();

        (await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm")).Refusal.Should().BeNull();
        Ticketing.Mode.Should().Be(TicketSalesMode.Closed);
        (await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Again")).Succeeded.Should().BeFalse();
        (await Service.GetCancellationProgressAsync(Ticketing.Id))!.ToDo.Should().Be(2);

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        Repo.Tickets.Should().OnlyContain(t => t.State == TicketCheckoutTicketState.Void);
        await Platform.Received(1).RefundAsync(Arg.Is<RefundRequest>(r => r.PlatformOrderId == first.PlatformOrderId && r.AmountMinor == 27500),
            Arg.Any<CancellationToken>());
        await Platform.Received(1).RefundAsync(Arg.Is<RefundRequest>(r => r.PlatformOrderId == second.PlatformOrderId && r.AmountMinor == 22500),
            Arg.Any<CancellationToken>());
        await Email.Received(2).SendAsync(Arg.Is<EmailMessage>(m => m.TemplateName == "ticket_event_cancelled"), Arg.Any<CancellationToken>());
        Repo.Events.Count(e => e.Kind == TicketCheckoutOrderEventKind.EventCancelled).Should().Be(2);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketSalesEventCancelled, Arg.Any<string>(), Ticketing.Id,
            Arg.Any<string>(), AdminId, Arg.Any<Guid?>(), Arg.Any<string?>());

        var progress = (await Service.GetCancellationProgressAsync(Ticketing.Id))!;
        progress.ToDo.Should().Be(0);
        progress.LiveTickets.Should().Be(0);
        progress.StillRefundableMinor.Should().Be(0);
        progress.DonationsMinor.Should().Be(1000);
        (progress.TicketMoneyMinor - progress.ChargedBackMinor - progress.RefundedMinor - progress.InFlightMinor - progress.StillRefundableMinor)
            .Should().Be(0);
    }

    [HumansFact]
    public async Task CancelEvent_ResaleSeller_IsNotToldNoRefund()
    {
        var old = await OfferedTicketAsync();

        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Delivery.DidNotReceiveWithAnyArgs().ResaleUnsoldAsync(default);
        Repo.Events.Should().NotContain(e => e.Kind == TicketCheckoutOrderEventKind.ResaleUnsold);
        Repo.Offers.Single().State.Should().Be(TicketResaleOfferState.Withdrawn);
        Repo.Tickets.Single(t => t.Id == old.Id).State.Should().Be(TicketCheckoutTicketState.Void);
    }

    [HumansFact]
    public async Task EveningBatch_CancelledEvent_IsSkipped()
    {
        var old = await OfferedTicketAsync();
        var buyer = await BuyPaidOrderAsync(Buy(), OtherBuyerId);
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        await Service.ReconcileOpenOrdersAsync();
        Platform.ClearReceivedCalls();
        Audit.ClearReceivedCalls();

        (await RefundBatchAsync()).Should().Be(new ResaleRefundBatch(0, 0, 0, 0));

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        Repo.Offers.Single().RefundId.Should().BeNull("nothing is held back: the cancellation already refunded the seller");
        Repo.Refunds.Select(r => r.Refund).Where(r => r.OrderId == old.OrderId || r.OrderId == buyer.Id)
            .Should().HaveCount(2).And.OnlyContain(r => r.AmountMinor == 22500 && r.State != RefundState.Failed);
        await Audit.DidNotReceive().LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [HumansFact]
    public async Task CancelEvent_RefundTurnedDown_IsNotRetried()
    {
        await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Failed, null, "card closed"));
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Platform.Received(1).RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        var progress = (await Service.GetCancellationProgressAsync(Ticketing.Id))!;
        progress.ToDo.Should().Be(0);
        progress.StillRefundableMinor.Should().Be(22500);
        progress.RefundsSince.Should().ContainSingle(r => r.State == RefundState.Failed && r.AmountMinor == 22500);
        Repo.Events.Should().ContainSingle(e => e.Kind == TicketCheckoutOrderEventKind.EventCancelled && e.Detail.Contains("by hand"));
        await Email.Received(1).SendAsync(Arg.Is<EmailMessage>(m => m.TemplateName == "ticket_event_cancelled"
            && m.HtmlBody.Contains("Tickets_Cancel_Email_RefundByHand")), Arg.Any<CancellationToken>());
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketCheckoutNeedsAttention, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => d.Contains("card closed")), Arg.Any<string>());
    }

    [HumansFact]
    public async Task CancelEventAsync_RefundFailsDuringRefresh_UsesManualNotice()
    {
        await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.Pending, "re_1", null),
                new RefundResult(RefundState.Failed, "re_1", "Card closed"));
        Email.ClearReceivedCalls();
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Should().ContainSingle().Which.Refund.State.Should().Be(RefundState.Failed);
        await Email.Received(1).SendAsync(Arg.Is<EmailMessage>(m => m.TemplateName == "ticket_event_cancelled"
            && m.HtmlBody.Contains("Tickets_Cancel_Email_RefundByHand")), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelEventAsync_ManualRefund_UsesManualNotice(bool retry)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        var manualUrl = new Uri("https://payments.example/refund");
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new RefundResult(RefundState.ManualRequired, null, "Bank transfer", manualUrl));
        Email.ClearReceivedCalls();
        if (retry)
            Email.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("outbox down")), Task.CompletedTask);
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        var notices = Email.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<EmailMessage>()
            .Where(m => string.Equals(m.TemplateName, "ticket_event_cancelled", StringComparison.Ordinal)).ToList();
        notices.Should().HaveCount(retry ? 2 : 1);
        notices.Should().OnlyContain(m => m.HtmlBody.Contains("Tickets_Cancel_Email_RefundByHand"));
        notices.Select(m => m.DeliveryId).Distinct().Should().ContainSingle();
        Repo.Refunds.Should().ContainSingle().Which.Refund.State.Should().Be(RefundState.ManualRequired);
        Repo.Refunds.Single().Refund.ManualRefundUrl.Should().Be(manualUrl.ToString());
        await Platform.Received(1).RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        order.CancellationEmailedAt.Should().NotBeNull();
        var progress = (await Service.GetCancellationProgressAsync(Ticketing.Id))!;
        progress.ToDo.Should().Be(0);
        progress.InFlightMinor.Should().Be(22500);
        Repo.Events.Where(e => e.Kind == TicketCheckoutOrderEventKind.EventCancelled)
            .Should().OnlyContain(e => e.Detail.Contains("by hand"));
    }

    [HumansFact]
    public async Task CancelEvent_EmailFails_IsSentNextRun()
    {
        await BuyPaidOrderAsync(Buy(), BuyerId);
        Email.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("outbox down")), Task.CompletedTask);
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        (await Service.GetCancellationProgressAsync(Ticketing.Id))!.ToDo.Should().Be(1);
        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Platform.Received(1).RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        var sent = Email.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<EmailMessage>()
            .Where(m => string.Equals(m.TemplateName, "ticket_event_cancelled", StringComparison.Ordinal)).ToList();
        sent.Should().HaveCount(2);
        sent.Should().OnlyContain(m => m.HtmlBody.Contains("Tickets_Cancel_Email_Refund") && m.DeliveryId == sent[0].DeliveryId);
        (await Service.GetCancellationProgressAsync(Ticketing.Id))!.ToDo.Should().Be(0);
    }

    [HumansFact]
    public async Task CancelEvent_DonationOnlyOrder_GetsNoRefund()
    {
        await BuyPaidOrderAsync(Buy(forSelf: false, donation: 5000), BuyerId);
        Email.ClearReceivedCalls();
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Platform.DidNotReceive().RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>());
        await Email.Received(1).SendAsync(Arg.Is<EmailMessage>(m => m.TemplateName == "ticket_event_cancelled"
            && m.HtmlBody.Contains("Tickets_Cancel_Email_Donation") && !m.HtmlBody.Contains("Tickets_Cancel_Email_Refund")),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task CancelledEvent_SettingsOrResale_AreRefused()
    {
        var adult = await PaidAdultAsync();
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        await Service.ReconcileOpenOrdersAsync();

        (await Service.As(Caller, AdminId).SetResaleOpenAsync(Ticketing.Id, true)).Succeeded.Should().BeFalse();
        (await Service.As(Caller, AdminId).RestoreTicketAsync(adult.Id, "Oops")).Refusal.Should().Be("The event is cancelled; its tickets stay void.");
    }

    [HumansFact]
    public async Task CancelEvent_ResaleBuyerPaying_Waits()
    {
        var adult = await OfferedTicketAsync();
        Repo.Offers.Single().State = TicketResaleOfferState.Reserved;
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();

        adult.State.Should().Be(TicketCheckoutTicketState.Offered);
        (await Service.GetCancellationProgressAsync(Ticketing.Id))!.ToDo.Should().Be(1);
    }

    [HumansFact]
    public async Task CancelEvent_TeamRefundAfter_LeavesRestOwed()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        (await Service.As(Caller, AdminId).VoidTicketAsync(child.Id, "Asked first", 5000, Guid.NewGuid())).Refusal.Should().BeNull();

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        await Platform.Received(1).RefundAsync(Arg.Is<RefundRequest>(r => r.PlatformOrderId == order.PlatformOrderId && r.AmountMinor == 22500),
            Arg.Any<CancellationToken>());
        var progress = (await Service.GetCancellationProgressAsync(Ticketing.Id))!;
        progress.ToDo.Should().Be(0);
        progress.StillRefundableMinor.Should().Be(0);
    }

    [HumansFact]
    public async Task CancelEvent_RefundCannotStart_IsRecordedFailed()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        order.PlatformOrderId = null;
        Email.ClearReceivedCalls();
        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");

        await Service.ReconcileOpenOrdersAsync();
        await Service.ReconcileOpenOrdersAsync();

        Repo.Refunds.Should().ContainSingle(r => r.Refund.OrderId == order.Id && r.Refund.State == RefundState.Failed);
        await Email.Received(1).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        Repo.Events.Should().ContainSingle(e => e.Kind == TicketCheckoutOrderEventKind.EventCancelled && e.Detail.Contains("by hand"));
        (await Service.GetCancellationProgressAsync(Ticketing.Id))!.ToDo.Should().Be(0);
    }

    [HumansFact]
    public async Task Void_Suggestion_StaysWithinRefundable()
    {
        Ticketing.ChildTypes = [new TicketChildType { Name = "Child", UnderAge = 13, PriceMinor = 5000 }];
        var order = await BuyPaidOrderAsync(Buy() with { Children = [new("Kid García", null)] }, BuyerId);
        var adult = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Adult);
        var child = Repo.Tickets.Single(t => t.Kind == TicketHolderKind.Child);

        var detail = (await Service.GetOrderDetailAsync(order.Id))!;
        detail.VoidRefundMinor(adult).Should().Be(27500);
        detail.VoidRefundMinor(child).Should().Be(5000);

        await Service.As(Caller, AdminId).RefundAsync(order.Id, 25000, "Partly back", Guid.NewGuid());
        (await Service.GetOrderDetailAsync(order.Id))!.VoidRefundMinor(adult).Should().Be(2500);
    }

    [HumansTheory]
    [InlineData("Pending", -1, false)]
    [InlineData("Pending", 1, true)]
    [InlineData("Processing", 1, false)]
    [InlineData("Expired", -1, true)]
    public void StuckOffers_OrderGone_ListsReservedOffer(string state, int hoursPastHold, bool stuck)
    {
        var holding = new TicketCheckoutOrder { Id = Guid.NewGuid(), State = Enum.Parse<TicketCheckoutOrderState>(state), ExpiresAt = Now - Duration.FromHours(hoursPastHold) };
        var offer = new TicketResaleOffer { Id = Guid.NewGuid(), State = TicketResaleOfferState.Reserved, ReservedByOrderId = holding.Id };
        var model = new ResaleViewModel(Ticketing.Id, "Event", Ticketing, [],
            new Dictionary<Guid, TicketCheckoutOrder> { [holding.Id] = holding }, Now);

        model.IsStuck(offer).Should().Be(stuck);
    }
}
