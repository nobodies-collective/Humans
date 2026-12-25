using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Jobs;
using Humans.Tickets.Services.Delivery;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>Buying and refunding, from the buy form to Stripe and back.</summary>
public sealed class TicketCheckoutFlowTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Checkout_TicketChildDonation_ChargesExactLines()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");

        var orderId = await CheckOutAsync(buyer, settingsId,
            ("childNames", "Noa"), ("childTypes", ChildType), ("donation", "12.34"));

        var session = Stripe.SessionFor(orderId);
        session.Lines.Select(l => l.AmountMinor).Should().Equal(WavePrice, ChildPrice, 1234);
        session.Lines[0].Name.Should().Contain(buyer.LegalName);
        session.Lines[1].Name.Should().Contain("Noa");
        (await OrderAsync(orderId)).TotalMinor.Should().Be(session.AmountTotal);
        (await TicketsAsync(orderId)).Should().BeEmpty("nothing is paid yet");
    }

    [HumansFact]
    public async Task Webhook_Paid_IssuesWorkingTicket()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");

        var orderId = await BuyAsync(buyer, settingsId, ("childNames", "Noa"), ("childTypes", ChildType));

        var tickets = await TicketsAsync(orderId);
        tickets.Select(t => (t.HolderName, t.HolderUserId, t.Kind)).Should().Equal(
            (buyer.LegalName, buyer.Id, TicketHolderKind.Adult), ("Noa", null, TicketHolderKind.Child));
        tickets[1].ParentTicketId.Should().Be(tickets[0].Id);
        (await AtGateAsync(tickets[0].Barcode))!.IsValid.Should().BeTrue();
        (await buyer.GetHtmlAsync("/Tickets/Buy/Mine")).Should().Contain(tickets[0].Barcode);

        var order = await OrderAsync(orderId);
        (order.State, order.FeeMinor, order.PaymentMethod).Should().Be((TicketCheckoutOrderState.Paid, FakeSession.FeeMinor, "card"));
        // One mail to the adult carries the child's code; the receipt goes to the buyer.
        (await MailsAsync("ticket_issued")).Should().ContainSingle(m => m.RecipientEmail == buyer.Email)
            .Which.HtmlBody.Should().ContainAll(tickets.Select(t => t.Barcode));
        (await MailsAsync("ticket_order_receipt")).Should().ContainSingle(m => m.RecipientEmail == buyer.Email);
    }

    [HumansFact]
    public async Task Webhook_DeliveredAgain_IssuesOnce()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var orderId = await CheckOutAsync(buyer, settingsId);
        var (body, signature) = Stripe.SessionEvent("checkout.session.completed", Stripe.Pay(orderId));

        // Stripe redelivers, at the same moment and later, while the buyer lands on the return page.
        Stripe.AnswerTogether("GET /v1/checkout/sessions/", 3);
        var answers = await Task.WhenAll(
            SendWebhookAsync(body, signature), SendWebhookAsync(body, signature), SendWebhookAsync(body, signature),
            buyer.Http.GetAsync($"/Tickets/Buy/Order/{orderId}"));
        var later = await SendWebhookAsync(body, signature);
        await Money.RunQueuedAsync(TicketDeliveryHandOff.JobId);

        answers.Append(later).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await TicketsAsync(orderId)).Should().ContainSingle();
        (await TimelineAsync(orderId, TicketCheckoutOrderEventKind.StateChanged)).Should().ContainSingle("only one of them carries out the payment");
        (await TimelineAsync(orderId, TicketCheckoutOrderEventKind.TicketsIssued)).Should().ContainSingle();
        (await MailsAsync("ticket_issued")).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Webhook_BadSignature_ChangesNothing()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var orderId = await CheckOutAsync(buyer, settingsId);
        var (body, signature) = Stripe.SessionEvent("checkout.session.completed", Stripe.Pay(orderId));

        (await SendWebhookAsync(body, FakeStripe.Sign(body, "whsec_someone_else"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendWebhookAsync(body.Replace("cs_test", "cs_live", StringComparison.Ordinal), signature)).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "the signature covers the body");

        (await OrderAsync(orderId)).State.Should().Be(TicketCheckoutOrderState.Pending);
        (await TicketsAsync(orderId)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Checkout_Abandoned_FreesLastTicket()
    {
        var settingsId = await OpenSalesAsync(t => t.Capacity = 1);
        var first = await Money.CreateMemberAsync("Ana");
        var second = await Money.CreateMemberAsync("Bea");
        var abandoned = await CheckOutAsync(first, settingsId);

        Money.Clock.Advance(Duration.FromMinutes(55));
        await PostBuyAsync(second, settingsId);
        Stripe.Sessions.Should().ContainSingle("the unpaid order still holds the only ticket");

        Money.Clock.Advance(Duration.FromMinutes(6));
        var bought = await BuyAsync(second, settingsId);

        (await TicketsAsync(bought)).Should().ContainSingle();
        (await SendWebhookAsync("checkout.session.expired", Stripe.SessionFor(abandoned))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await OrderAsync(abandoned)).State.Should().Be(TicketCheckoutOrderState.Expired);
    }

    [HumansFact]
    public async Task Refund_TicketMoney_KeepsTicket()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var orderId = await BuyAsync(buyer, settingsId, ("donation", "20"));

        await RefundAsync(team, orderId, "145.01");
        Stripe.Refunds.Should().BeEmpty("the donation is not refunded, so 145.00 is the most");

        await RefundAsync(team, orderId, "145.00");
        await RefundAsync(team, orderId, "0.01");

        var refund = Stripe.Refunds.Should().ContainSingle().Subject;
        (refund.AmountMinor, refund.IntentId).Should().Be((WavePrice, Stripe.SessionFor(orderId).IntentId));
        (await OrderAsync(orderId)).RefundedMinor.Should().Be(WavePrice);
        (await AdultTicketAsync(orderId)).State.Should().Be(TicketCheckoutTicketState.Valid);
    }

    [HumansFact]
    public async Task Refund_AnswerLost_SendsOnce()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var orderId = await BuyAsync(buyer, settingsId);

        Stripe.Fault = request => request is "POST /v1/refunds" ? StripeFault.LosesAnswer : null;
        await RefundAsync(team, orderId, "145.00");
        Stripe.Fault = null;
        (await RefundsAsync(orderId)).Should().ContainSingle().Which.State.Should().Be(RefundState.Pending);

        await RefundAsync(team, orderId, "145.00");
        await Money.RunJobAsync<TicketCheckoutReconcileJob>();

        Stripe.Refunds.Should().ContainSingle();
        (await RefundsAsync(orderId)).Should().ContainSingle().Which.State.Should().Be(RefundState.Succeeded);
    }

    private static async Task RefundAsync(TestMember team, Guid orderId, string amount) =>
        (await team.PostAsync($"/Tickets/Admin/Sales/Order/{orderId}/Refund", ("amount", amount), ("reason", "Cannot come"),
            ("refundId", Guid.NewGuid().ToString())))
            .StatusCode.Should().Be(HttpStatusCode.Redirect);

    private Task<IssuedTicketInfo?> AtGateAsync(string barcode) =>
        Money.AsSystemAsync(sp => sp.GetRequiredService<ITicketGateLookup>().FindIssuedTicketAsync(barcode));

    private async Task<IReadOnlyList<TicketCheckoutOrderEvent>> TimelineAsync(Guid orderId, TicketCheckoutOrderEventKind kind) =>
        [.. (await FromTicketsAsync(r => r.GetOrderEventsAsync(orderId))).Where(e => e.Kind == kind)];
}
