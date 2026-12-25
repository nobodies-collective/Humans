using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain.Checkout;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>Who holds a ticket: moved to somebody else, bought for others, and the child and companion beside an adult.</summary>
public sealed class TicketHolderFlowTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Move_FullPriceTicket_ChangesHolder()
    {
        var settingsId = await OpenSalesAsync();
        var from = await Money.CreateMemberAsync("Ana");
        var to = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        // Bought by a third person, so neither of the two sees the order as its buyer.
        var orderId = await BuyAsync(await Money.CreateMemberAsync("Cleo"), settingsId, ("otherEmails", from.Email));
        var ticket = (await TicketsAsync(orderId)).Single(t => t.HolderUserId == from.Id);

        await MoveAsync(team, ticket, to);

        (await TicketAsync(ticket.Id)).HolderUserId.Should().Be(to.Id);
        (await StatusAsync(settingsId, from.Id), await StatusAsync(settingsId, to.Id))
            .Should().Be((null, ParticipationStatus.Ticketed));
        (await to.Http.GetAsync($"/Tickets/Buy/Order/{orderId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await from.Http.GetAsync($"/Tickets/Buy/Order/{orderId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [HumansFact]
    public async Task Move_ToSomeoneMidCheckout_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var from = await Money.CreateMemberAsync("Ana");
        var to = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var ticket = await AdultTicketAsync(await BuyAsync(from, settingsId));
        await CheckOutAsync(to, settingsId);

        await MoveAsync(team, ticket, to);

        (await TicketAsync(ticket.Id)).HolderUserId.Should().Be(from.Id, "an unpaid order counts as holding a ticket");
    }

    [HumansFact]
    public async Task Move_TicketWithChild_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var from = await Money.CreateMemberAsync("Ana");
        var to = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var ticket = await AdultTicketAsync(await BuyAsync(from, settingsId, ("childNames", "Noa"), ("childTypes", ChildType)));

        await MoveAsync(team, ticket, to);

        (await TicketAsync(ticket.Id)).HolderUserId.Should().Be(from.Id);
    }

    [HumansFact]
    public async Task Buy_ChildWithoutOwnTicket_Refuses()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        var other = await Money.CreateMemberAsync("Bea");

        await buyer.PostAsync("/Tickets/Buy", ("settingsId", settingsId.ToString()), ("forSelf", "false"),
            ("otherEmails", other.Email), ("childNames", "Noa"), ("childTypes", ChildType));
        Stripe.Sessions.Should().BeEmpty();

        await buyer.PostAsync("/Tickets/Buy", ("settingsId", settingsId.ToString()), ("forSelf", "false"),
            ("otherEmails", other.Email));
        Stripe.Sessions.Should().ContainSingle("the same order without the child is fine");
    }

    [HumansFact]
    public async Task Companion_Approved_GetsFreeTicket()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var companion = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var parent = await AdultTicketAsync(await BuyAsync(holder, settingsId));

        await ApproveCompanionAsync(settingsId, holder, parent, companion, team);

        var issued = (await EventTicketsAsync(settingsId)).Should().ContainSingle(t => t.Kind == TicketHolderKind.Companion).Subject;
        (issued.HolderUserId, issued.ParentTicketId, issued.PricePaidMinor, issued.State)
            .Should().Be((companion.Id, parent.Id, 0L, TicketCheckoutTicketState.Valid));
        Stripe.Sessions.Should().ContainSingle("nobody pays for a companion");
        (await StatusAsync(settingsId, companion.Id)).Should().Be(ParticipationStatus.Ticketed);
        await PostBuyAsync(companion, settingsId);
        Stripe.Sessions.Should().ContainSingle("a companion ticket is the one ticket they may hold");
    }

    [HumansFact]
    public async Task Companion_AdultVoided_VoidsToo()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var companion = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var parent = await AdultTicketAsync(await BuyAsync(holder, settingsId));
        await ApproveCompanionAsync(settingsId, holder, parent, companion, team);

        await team.PostAsync($"/Tickets/Admin/Sales/Order/{parent.OrderId}/Ticket/{parent.Id}/Void",
            ("reason", "Cannot come"), ("refund", "145.00"), ("noRefund", "false"), ("refundId", Guid.NewGuid().ToString()));

        (await EventTicketsAsync(settingsId)).Should().HaveCount(2).And.OnlyContain(t => t.State == TicketCheckoutTicketState.Void);
        Stripe.Refunds.Should().ContainSingle().Which.AmountMinor.Should().Be(WavePrice);
        (await StatusAsync(settingsId, companion.Id)).Should().BeNull();
    }

    private async Task ApproveCompanionAsync(
        Guid settingsId, TestMember holder, TicketCheckoutTicket parent, TestMember companion, TestMember team)
    {
        await holder.PostAsync($"/Tickets/Buy/Mine/{parent.Id}/Companion", ("companionEmail", companion.Email), ("note", "My carer"));
        var request = (await FromTicketsAsync(r => r.GetCompanionRequestsForSettingsAsync(settingsId))).Single();
        await team.PostAsync($"/Tickets/Admin/Sales/{settingsId}/Companions/{request.Id}", ("approve", "true"));
    }

    private static Task<HttpResponseMessage> MoveAsync(TestMember team, TicketCheckoutTicket ticket, TestMember to) =>
        team.PostAsync($"/Tickets/Admin/Sales/Order/{ticket.OrderId}/Ticket/{ticket.Id}/Rename",
            ("holderName", to.LegalName), ("holderEmail", to.Email), ("reason", "Cannot come"));

    private async Task<TicketCheckoutTicket> TicketAsync(Guid id) => (await FromTicketsAsync(r => r.GetTicketAsync(id)))!;

    private Task<IReadOnlyList<TicketCheckoutTicket>> EventTicketsAsync(Guid settingsId) =>
        FromTicketsAsync(r => r.GetTicketsForSettingsAsync(settingsId));

    private Task<ParticipationStatus?> StatusAsync(Guid settingsId, Guid userId) =>
        Money.AsSystemAsync(async sp =>
        {
            var eventId = (await sp.GetRequiredService<ITicketCheckoutRepository>().GetTicketingSettingsAsync(settingsId))!.EventSettingsId;
            return await sp.GetRequiredService<TicketsDbContext>().EventParticipations.AsNoTracking()
                .Where(p => p.UserId == userId && p.EventSettingsId == eventId).Select(p => p.Status).SingleOrDefaultAsync();
        });
}
