using AwesomeAssertions;
using Humans.Email.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Checkout;

/// <summary>The ticketing team hears of a chargeback when it opens, and every day while it stays open.</summary>
public sealed class TicketCheckoutServiceChargebackTests : CheckoutServiceFixture
{
    private const string Alert = "ticket_chargeback_alert";
    private const string Reminder = "ticket_chargeback_reminder";

    private async Task<TicketCheckoutOrder> ChargedBackOrderAsync(long chargedBackMinor = 22500)
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        await ReportChargebackAsync(order, chargedBackMinor);
        return order;
    }

    private async Task ReportChargebackAsync(TicketCheckoutOrder order, long chargedBackMinor)
    {
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now, ChargedBackMinor: chargedBackMinor));
        await Service.PlatformOrderChangedAsync("test", order.PlatformOrderId!);
    }

    private List<EmailMessage> Mails(string template) =>
        [.. Email.ReceivedCalls()
            .Select(c => c.GetArguments().FirstOrDefault())
            .OfType<EmailMessage>()
            .Where(m => string.Equals(m.TemplateName, template, StringComparison.Ordinal))];

    [HumansFact]
    public async Task Chargeback_Opened_MailsTeamWithOrderLink()
    {
        var order = await ChargedBackOrderAsync();

        var mail = Mails(Alert).Should().ContainSingle().Which;
        mail.RecipientEmail.Should().Be(TicketConstants.TicketsTeamEmail);
        mail.Subject.Should().Contain(order.Reference);
        mail.HtmlBody.Should().Contain($"/Tickets/Admin/Sales/Order/{order.Id}")
            .And.Contain("225.00 EUR")
            .And.Contain(Event.EventName)
            .And.Contain(Repo.Tickets.Single(t => t.OrderId == order.Id).Barcode);
        Repo.Tickets.Should().OnlyContain(t => t.State == TicketCheckoutTicketState.Valid, "a chargeback never voids by itself");
    }

    [HumansFact]
    public async Task Chargeback_ReadAgain_MailsOnce()
    {
        var order = await ChargedBackOrderAsync();

        await Service.PlatformOrderChangedAsync("test", order.PlatformOrderId!);
        await Service.RefreshOrderAsync(order.Id);
        await Service.ReconcileOpenOrdersAsync();

        Mails(Alert).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Chargeback_Grows_MailsAgain()
    {
        var order = await ChargedBackOrderAsync(10000);

        await ReportChargebackAsync(order, 22500);

        Mails(Alert).Should().HaveCount(2);
    }

    [HumansFact]
    public async Task Chargeback_Won_MailsNothing()
    {
        var order = await ChargedBackOrderAsync();

        await ReportChargebackAsync(order, 0);

        Mails(Alert).Should().ContainSingle("only the opening is mailed");
    }

    [HumansFact]
    public async Task Reminder_OpenChargeback_ListsOrder()
    {
        var order = await ChargedBackOrderAsync();

        (await Service.RemindOpenChargebacksAsync()).Should().Be(1);

        Mails(Reminder).Should().ContainSingle().Which.HtmlBody.Should().Contain($"Order {order.Reference}");
    }

    [HumansFact]
    public async Task Reminder_WonSinceLastRead_SendsNothing()
    {
        var order = await ChargedBackOrderAsync();
        Platform.GetStatusAsync(order.PlatformOrderId!, Arg.Any<CancellationToken>())
            .Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now));

        (await Service.RemindOpenChargebacksAsync()).Should().Be(0);

        order.ChargedBackMinor.Should().Be(0);
        Mails(Reminder).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Reminder_TicketsVoided_SendsNothing()
    {
        var order = await ChargedBackOrderAsync();
        var adult = Repo.Tickets.Single(t => t.OrderId == order.Id);
        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Stolen card", 0, Guid.NewGuid())).Refusal.Should().BeNull();

        (await Service.RemindOpenChargebacksAsync()).Should().Be(0);

        Mails(Reminder).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Reminder_NoChargeback_SendsNothing()
    {
        await PaidAdultAsync();

        (await Service.RemindOpenChargebacksAsync()).Should().Be(0);

        Mails(Reminder).Should().BeEmpty();
    }
}
