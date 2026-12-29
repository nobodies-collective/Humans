using System.Net;
using AwesomeAssertions;
using Humans.Gate.Domain;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Jobs;
using NodaTime;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>A ticket handed back, the queue it waits in, and the money that follows its sale.</summary>
public sealed class TicketResaleFlowTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Buy_TwoInQueue_SellsOldestFirst()
    {
        var settingsId = await OpenSalesAsync();
        var (late, early) = (await Money.CreateMemberAsync("Late"), await Money.CreateMemberAsync("Early"));
        var lateTicket = await AdultTicketAsync(await BuyAsync(late, settingsId));
        var earlyTicket = await AdultTicketAsync(await BuyAsync(early, settingsId));
        await OfferForResaleAsync(early, earlyTicket.Id);
        Money.Clock.Advance(Duration.FromMinutes(1));
        await OfferForResaleAsync(late, lateTicket.Id);

        var orderId = await CheckOutAsync(await Money.CreateMemberAsync("Next"), settingsId);

        var sold = await OfferAsync(settingsId, earlyTicket.Id);
        (sold.State, sold.ReservedByOrderId).Should().Be((TicketResaleOfferState.Reserved, orderId));
        (await OfferAsync(settingsId, lateTicket.Id)).State.Should().Be(TicketResaleOfferState.Open);
    }

    [HumansFact]
    public async Task Resale_Paid_ReplacesWholeFamily()
    {
        var settingsId = await OpenSalesAsync(t => t.Capacity = 2);
        var holder = await Money.CreateMemberAsync("Ana");
        var next = await Money.CreateMemberAsync("Bea");
        var soldOrder = await BuyAsync(holder, settingsId, ("childNames", "Noa"), ("childTypes", ChildType));
        await OfferForResaleAsync(holder, (await AdultTicketAsync(soldOrder)).Id);

        var bought = await AdultTicketAsync(await BuyAsync(next, settingsId));

        var old = await TicketsAsync(soldOrder);
        old.Select(t => t.State).Should().Equal(TicketCheckoutTicketState.Resold, TicketCheckoutTicketState.Void);
        (bought.State, bought.HolderUserId).Should().Be((TicketCheckoutTicketState.Valid, next.Id));
        old.Select(t => t.Barcode).Should().NotContain(bought.Barcode);
        (await OfferAsync(settingsId, old[0].Id)).RefundOwedMinor.Should().Be(WavePrice + ChildPrice, "the child's ticket goes with it");
        (await MailsAsync("ticket_resale_sold")).Should().ContainSingle(m => m.RecipientEmail == holder.Email);
    }

    [HumansFact]
    public async Task Resale_BuyerAbandons_ReturnsToQueue()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var ticket = await AdultTicketAsync(await BuyAsync(holder, settingsId));
        await OfferForResaleAsync(holder, ticket.Id);
        await CheckOutAsync(await Money.CreateMemberAsync("Bea"), settingsId);

        Money.Clock.Advance(Duration.FromMinutes(61));
        await Money.RunJobAsync<TicketCheckoutReconcileJob>();

        var offer = await OfferAsync(settingsId, ticket.Id);
        (offer.State, offer.ReservedByOrderId).Should().Be((TicketResaleOfferState.Open, null));
        var orderId = await CheckOutAsync(await Money.CreateMemberAsync("Cleo"), settingsId);
        (await OfferAsync(settingsId, ticket.Id)).ReservedByOrderId.Should().Be(orderId);
    }

    [HumansFact]
    public async Task Gate_TicketInResale_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var ticket = await AdultTicketAsync(await BuyAsync(holder, settingsId));
        await OfferForResaleAsync(holder, ticket.Id);
        var gate = await OpenGateAsync(settingsId);

        await AdmitAsync(gate, ticket.Barcode);
        (await holder.PostAsync($"/Tickets/Buy/Mine/{ticket.Id}/Withdraw")).StatusCode.Should().Be(HttpStatusCode.Redirect);
        await AdmitAsync(gate, ticket.Barcode);

        (await ScansAsync(ticket.Barcode)).Select(s => s.Verdict).Should().Equal(GateVerdict.RejectedInvalid, GateVerdict.Admitted);
    }

    [HumansFact]
    public async Task Offer_AdmittedAtGate_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var ticket = await AdultTicketAsync(await BuyAsync(holder, settingsId));
        await AdmitAsync(await OpenGateAsync(settingsId), ticket.Barcode);
        (await ScansAsync(ticket.Barcode)).Single().Verdict.Should().Be(GateVerdict.Admitted);

        await holder.PostAsync($"/Tickets/Buy/Mine/{ticket.Id}/Offer");

        (await FromTicketsAsync(r => r.GetTicketAsync(ticket.Id)))!.State.Should().Be(TicketCheckoutTicketState.Valid);
        (await FromTicketsAsync(r => r.GetOffersForSettingsAsync(settingsId))).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Offer_ChargedBackOrder_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var orderId = await BuyAsync(holder, settingsId);
        Stripe.Dispute(orderId);
        await SendWebhookAsync("checkout.session.completed", Stripe.SessionFor(orderId));

        var ticket = await AdultTicketAsync(orderId);
        await holder.PostAsync($"/Tickets/Buy/Mine/{ticket.Id}/Offer");

        (await OrderAsync(orderId)).ChargedBackMinor.Should().Be(WavePrice);
        (await AdultTicketAsync(orderId)).State.Should().Be(TicketCheckoutTicketState.Valid, "a chargeback alone voids nothing, and blocks resale");
        (await MailsAsync("ticket_chargeback_alert")).Should().ContainSingle();
    }
}
