using System.Net;
using System.Text;
using AwesomeAssertions;
using Humans.Base.Extensions;
using Humans.BoxOffice.Services;
using Humans.Email.Data;
using Humans.Email.Domain;
using Humans.Gate.Data;
using Humans.Gate.Domain;
using Humans.Integration.Tests.Infrastructure;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>An event on sale through Box Office, bought from by real members over HTTP.</summary>
public abstract class TicketsFlowTestBase(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private protected const string EventName = "Test Burn";
    private protected const long WavePrice = 14500;
    private protected const long ChildPrice = 2500;
    private protected const string ChildType = "Kid";

    private protected MoneyWebApplicationFactory Money => (MoneyWebApplicationFactory)Factory;

    private protected FakeStripe Stripe => Money.Stripe;

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) =>
        new MoneyWebApplicationFactory(connectionString);

    /// <summary>An event half a year out with one wave on sale. Returns its ticketing settings' id.</summary>
    private protected async Task<Guid> OpenSalesAsync(Action<TicketingSettings>? change = null)
    {
        var now = Money.Clock.GetCurrentInstant();
        var gate = now.InUtc().Date.PlusDays(180);
        var ticketing = new TicketingSettings
        {
            Id = Guid.NewGuid(),
            EventSettingsId = Guid.NewGuid(),
            PlatformKey = BoxOfficePlatform.PlatformKey,
            Mode = TicketSalesMode.Open,
            Capacity = 100,
            TicketVatRate = 0.10m,
            Waves = [new TicketSalesWave { Name = "Wave 1", EndsOn = gate.PlusDays(-1), PriceMinor = WavePrice }],
            ChildTypes = [new TicketChildType { Name = ChildType, UnderAge = 13, PriceMinor = ChildPrice }],
            ResaleOpenedAt = now,
            Switches = new TicketingSwitches(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        change?.Invoke(ticketing);
        await Money.AsSystemAsync(async sp =>
        {
            await sp.GetRequiredService<IEventSettingsSeeding>().CreateActiveEventAsync(new EventSettingsInfo(
                Id: ticketing.EventSettingsId,
                EventName: EventName,
                Year: gate.Year,
                TimeZoneId: "Europe/Madrid",
                GateOpeningDate: gate,
                BuildStartOffset: -14,
                EventEndOffset: 6,
                StrikeEndOffset: 9,
                EarlyEntryCapacity: new Dictionary<int, int>(),
                BarriosEarlyEntryAllocation: null,
                EarlyEntryClose: null));
            await sp.GetRequiredService<ITicketCheckoutRepository>().SaveTicketingSettingsAsync(ticketing);
        });
        return ticketing.Id;
    }

    private protected static Task<HttpResponseMessage> PostBuyAsync(
        TestMember buyer, Guid settingsId, params (string Name, string? Value)[] more) =>
        buyer.PostAsync("/Tickets/Buy", [("settingsId", settingsId.ToString()), ("forSelf", "true"), .. more]);

    /// <summary>Checks out and returns the order waiting on Stripe's payment page.</summary>
    private protected async Task<Guid> CheckOutAsync(
        TestMember buyer, Guid settingsId, params (string Name, string? Value)[] more)
    {
        var known = Stripe.Sessions.Count;
        var response = await PostBuyAsync(buyer, settingsId, more);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var session = Stripe.Sessions.Should().HaveCount(known + 1, "the buy form should have opened a payment page").And.Subject.Last();
        response.Headers.Location!.OriginalString.Should().Be(session.Url);
        return Guid.Parse(session.OrderId);
    }

    /// <summary>The buyer pays, Stripe's webhook arrives, and the queued ticket mail goes to the outbox.</summary>
    private protected async Task PayAsync(Guid orderId)
    {
        var session = Stripe.Pay(orderId);
        (await SendWebhookAsync("checkout.session.completed", session)).StatusCode.Should().Be(HttpStatusCode.OK);
        await Money.RunQueuedAsync(TicketDeliveryHandOff.JobId);
    }

    private protected async Task<Guid> BuyAsync(TestMember buyer, Guid settingsId, params (string Name, string? Value)[] more)
    {
        var orderId = await CheckOutAsync(buyer, settingsId, more);
        await PayAsync(orderId);
        return orderId;
    }

    private protected Task<HttpResponseMessage> SendWebhookAsync(string type, FakeSession session)
    {
        var (body, signature) = Stripe.SessionEvent(type, session);
        return SendWebhookAsync(body, signature);
    }

    private protected async Task<HttpResponseMessage> SendWebhookAsync(string body, string signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/BoxOffice/StripeWebhook");
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        request.Headers.Add("Stripe-Signature", signature);
        return await Client.SendAsync(request);
    }

    private protected Task<T> FromTicketsAsync<T>(Func<ITicketCheckoutRepository, Task<T>> read) =>
        Money.AsSystemAsync(sp => read(sp.GetRequiredService<ITicketCheckoutRepository>()));

    private protected async Task<TicketCheckoutOrder> OrderAsync(Guid orderId) =>
        (await FromTicketsAsync(r => r.GetOrderAsync(orderId)))!;

    /// <summary>The order's tickets, the adult first.</summary>
    private protected async Task<IReadOnlyList<TicketCheckoutTicket>> TicketsAsync(Guid orderId) =>
        [.. (await FromTicketsAsync(r => r.GetTicketsForOrderAsync(orderId))).OrderBy(t => t.LineIndex)];

    private protected async Task<TicketCheckoutTicket> AdultTicketAsync(Guid orderId) => (await TicketsAsync(orderId))[0];

    private protected Task<IReadOnlyList<TicketCheckoutRefund>> RefundsAsync(Guid orderId) =>
        FromTicketsAsync(r => r.GetRefundsAsync(orderId));

    private protected async Task<TicketResaleOffer> OfferAsync(Guid settingsId, Guid ticketId) =>
        (await FromTicketsAsync(r => r.GetOffersForSettingsAsync(settingsId))).Single(o => o.TicketId == ticketId);

    private protected Task<List<EmailOutboxMessage>> MailsAsync(string template) =>
        Money.AsSystemAsync(sp => sp.GetRequiredService<EmailDbContext>().EmailOutboxMessages
            .AsNoTracking().Where(m => m.TemplateName == template).ToListAsync());

    /// <summary>The holder puts their ticket up for resale from their tickets page.</summary>
    private protected async Task OfferForResaleAsync(TestMember holder, Guid ticketId)
    {
        (await holder.PostAsync($"/Tickets/Buy/Mine/{ticketId}/Offer")).StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await FromTicketsAsync(r => r.GetTicketAsync(ticketId)))!.State.Should().Be(TicketCheckoutTicketState.Offered);
    }

    /// <summary>General entry is open. Returns the gate team member who scans.</summary>
    private protected async Task<TestMember> OpenGateAsync(Guid settingsId)
    {
        var settings = await FromTicketsAsync(r => r.GetTicketingSettingsAsync(settingsId));
        var gate = await Money.CreateMemberAsync("Gata", TicketsRoles.TicketsAdmin);
        var opensAt = Money.Clock.GetCurrentInstant() - Duration.FromHours(1);
        var response = await gate.PostAsync("/Gate/Admin",
            ("eventId", settings!.EventSettingsId.ToString()), ("generalEntryOpensAtUtc", opensAt.ToIso8601()));
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        return gate;
    }

    /// <summary>The gate scans the ticket and has seen the holder's ID.</summary>
    private protected static async Task AdmitAsync(TestMember gate, string barcode) =>
        (await gate.PostAsync("/Gate/Decision", ("barcode", barcode), ("idConfirmed", "true"))).StatusCode.Should().Be(HttpStatusCode.OK);

    /// <summary>Every scan of the ticket, oldest first.</summary>
    private protected Task<List<GateScanEvent>> ScansAsync(string barcode) =>
        Money.AsSystemAsync(sp => sp.GetRequiredService<GateDbContext>().GateScanEvents
            .AsNoTracking().Where(e => e.Barcode == barcode).OrderBy(e => e.OccurredAt).ToListAsync());
}
