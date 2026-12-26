using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Base.Interfaces;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Jobs;
using Humans.Tickets.Services.Delivery;
using NodaTime;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>Tickets' scheduled jobs: what a run does, what the next one leaves alone, and what survives a failure half-way.</summary>
public sealed class TicketJobTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Reconcile_WebhookLost_IssuesOnce()
    {
        var settingsId = await OpenSalesAsync();
        var orderId = await CheckOutAsync(await Money.CreateMemberAsync("Ana"), settingsId);
        Stripe.Pay(orderId);

        await ReconcileAsync();
        var first = await TicketsAsync(orderId);
        await ReconcileAsync();

        first.Should().ContainSingle().Which.State.Should().Be(TicketCheckoutTicketState.Valid);
        (await TicketsAsync(orderId)).Select(t => t.Id).Should().Equal(first.Select(t => t.Id));
        (await MailsAsync("ticket_issued")).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Reconcile_OneOrderUnreadable_SettlesTheRest()
    {
        var settingsId = await OpenSalesAsync();
        var unreadable = await CheckOutAsync(await Money.CreateMemberAsync("Ana"), settingsId);
        var readable = await CheckOutAsync(await Money.CreateMemberAsync("Bea"), settingsId);
        var path = $"GET /v1/checkout/sessions/{Stripe.Pay(unreadable).Id}";
        Stripe.Pay(readable);

        Stripe.Fault = request => string.Equals(request, path, StringComparison.Ordinal) ? StripeFault.ServerError : null;
        await ReconcileAsync();
        (await OrderAsync(unreadable)).State.Should().Be(TicketCheckoutOrderState.Pending);
        (await TicketsAsync(readable)).Should().ContainSingle();

        Stripe.Fault = null;
        await ReconcileAsync();
        (await TicketsAsync(unreadable)).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Reconcile_EventCancelled_RefundsTicketsOnly()
    {
        var settingsId = await OpenSalesAsync();
        var admin = await Money.CreateMemberAsync("Ada", RoleNames.Admin);
        var orderId = await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId, ("donation", "20"));
        await admin.PostAsync($"/Tickets/Admin/Sales/{settingsId}/Cancel", ("reason", "Storm"), ("confirmName", EventName));

        await ReconcileAsync();
        await ReconcileAsync();

        (await AdultTicketAsync(orderId)).State.Should().Be(TicketCheckoutTicketState.Void);
        Stripe.Refunds.Should().ContainSingle().Which.AmountMinor.Should().Be(WavePrice, "the donation stays");
        (await MailsAsync("ticket_event_cancelled")).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Reconcile_EventCancelled_StoresRefundedAmount()
    {
        var settingsId = await OpenSalesAsync();
        var admin = await Money.CreateMemberAsync("Ada", RoleNames.Admin);
        var orderId = await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId);
        await admin.PostAsync($"/Tickets/Admin/Sales/{settingsId}/Cancel", ("reason", "Storm"), ("confirmName", EventName));

        await ReconcileAsync();

        var order = await OrderAsync(orderId);
        order.RefundedMinor.Should().Be(WavePrice);
        order.CancellationEmailedAt.Should().NotBeNull();
    }

    [HumansFact]
    public async Task ResaleRefund_SaleHeld_RefundsHolderOnce()
    {
        var (_, soldOrder, _) = await SellInResaleAsync();

        Money.Clock.Advance(Duration.FromHours(11));
        await RefundResalesAsync();
        Stripe.Refunds.Should().BeEmpty("the sale has to hold for twelve hours");

        Money.Clock.Advance(Duration.FromHours(2));
        await RefundResalesAsync();
        await RefundResalesAsync();

        var refund = Stripe.Refunds.Should().ContainSingle().Subject;
        (refund.AmountMinor, refund.IntentId).Should().Be((WavePrice, Stripe.SessionFor(soldOrder).IntentId));
    }

    [HumansFact]
    public async Task ResaleRefund_BuyerChargedBack_LeavesToTeam()
    {
        var (_, soldOrder, boughtOrder) = await SellInResaleAsync();
        // No webhook: the job has to ask Stripe before it pays out.
        Stripe.Dispute(boughtOrder);

        Money.Clock.Advance(Duration.FromHours(13));
        await RefundResalesAsync();
        await RefundResalesAsync();

        Stripe.Refunds.Should().BeEmpty();
        (await RefundsAsync(soldOrder)).Should().ContainSingle().Which.State.Should().Be(RefundState.Failed);
    }

    [HumansFact]
    public async Task ResaleRefund_AnswerLost_RefundsOnce()
    {
        var (_, soldOrder, _) = await SellInResaleAsync();
        Money.Clock.Advance(Duration.FromHours(13));

        Stripe.Fault = request => request is "POST /v1/refunds" ? StripeFault.LosesAnswer : null;
        await RefundResalesAsync();
        Stripe.Fault = null;
        await RefundResalesAsync();
        await ReconcileAsync();

        Stripe.Refunds.Should().ContainSingle();
        (await RefundsAsync(soldOrder)).Should().ContainSingle().Which.State.Should().Be(RefundState.Succeeded);
    }

    [HumansFact]
    public async Task JoinInvitation_TwoDaysOn_SendsOnce()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var orderId = await BuyAsync(buyer, settingsId, ("childNames", "Noa"), ("childTypes", ChildType));

        Money.Clock.Advance(Duration.FromHours(47));
        await Money.RunJobAsync<TicketJoinInvitationJob>();
        (await MailsAsync("ticket_join_invitation")).Should().BeEmpty();

        Money.Clock.Advance(Duration.FromHours(2));
        await Money.RunJobAsync<TicketJoinInvitationJob>();
        await Money.RunJobAsync<TicketJoinInvitationJob>();

        (await MailsAsync("ticket_join_invitation")).Should().ContainSingle().Which.RecipientEmail.Should().Be(buyer.Email);
        (await AdultTicketAsync(orderId)).JoinInvitationDueAt.Should().BeNull("Email drops a repeat, so only this shows the job is done with it");
    }

    [HumansFact]
    public async Task EventErasure_HoldPassed_ErasesOnce()
    {
        var settingsId = await OnPretixAsync("burn");

        await EraseAsync();
        Money.PretixRequests.Should().BeEmpty("the event is still ahead");

        Money.Clock.Advance(Duration.FromDays(180 + 365));
        await EraseAsync();
        var asked = Money.PretixRequests.Count;
        await EraseAsync();

        asked.Should().BePositive();
        Money.PretixRequests.Should().HaveCount(asked, "an erased event is not asked about again");
        (await ErasedAtAsync(settingsId)).Should().NotBeNull();
    }

    [HumansFact]
    public async Task EventErasure_OneFails_ErasesTheRest()
    {
        var failing = await OnPretixAsync("burn-a");
        var other = await OnPretixAsync("burn-b");
        Money.Clock.Advance(Duration.FromDays(180 + 365));

        Money.PretixFault = path => path.Contains("burn-a", StringComparison.Ordinal);
        await EraseAsync();
        (await ErasedAtAsync(failing), await ErasedAtAsync(other) is not null).Should().Be((null, true));

        Money.PretixFault = null;
        await EraseAsync();
        (await ErasedAtAsync(failing)).Should().NotBeNull();
    }

    /// <summary>Box Office keeps nothing per event, so the erasure needs an event sold through pretix.</summary>
    private Task<Guid> OnPretixAsync(string slug) => OpenSalesAsync(t =>
    {
        t.PlatformKey = "pretix";
        t.PlatformEventRef = slug;
    });

    private Task EraseAsync() => Money.RunJobAsync<TicketEventErasureJob>();

    private async Task<Instant?> ErasedAtAsync(Guid settingsId) =>
        (await FromTicketsAsync(r => r.GetTicketingSettingsAsync(settingsId)))!.PersonalDataErasedAt;

    private Task ReconcileAsync() => RunWithMailAsync<TicketCheckoutReconcileJob>();

    private Task RefundResalesAsync() => RunWithMailAsync<TicketResaleRefundJob>();

    private async Task RunWithMailAsync<TJob>() where TJob : IRecurringJob
    {
        await Money.RunJobAsync<TJob>();
        await Money.RunQueuedAsync(TicketDeliveryHandOff.JobId);
    }

    /// <summary>One holder's ticket sold to the next buyer, both orders paid.</summary>
    private async Task<(Guid SettingsId, Guid SoldOrder, Guid BoughtOrder)> SellInResaleAsync()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var soldOrder = await BuyAsync(holder, settingsId);
        await OfferForResaleAsync(holder, (await AdultTicketAsync(soldOrder)).Id);
        return (settingsId, soldOrder, await BuyAsync(await Money.CreateMemberAsync("Bea"), settingsId));
    }
}
