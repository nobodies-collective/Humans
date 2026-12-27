using AwesomeAssertions;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Xunit;

namespace Humans.Tickets.Tests.Services.Checkout;

public sealed class TicketGateLookupTests : CheckoutServiceFixture
{
    private readonly TicketGateLookup _lookup;

    public TicketGateLookupTests()
    {
        _lookup = new TicketGateLookup(Repo, Clock);
    }

    [HumansFact]
    public async Task Gate_IssuedTicketCode_FindsTicket()
    {
        var ticket = AddTicket(holder: BuyerId, classLabel: "Low income");

        var found = await _lookup.FindIssuedTicketAsync($" {ticket.Barcode} ");

        found.Should().Be(new IssuedTicketInfo(ticket.Id, Event.Id, ticket.Barcode, "Ana García", BuyerId, BuyerId,
            "Low income", IsValid: true));
        (await _lookup.FindIssuedTicketAsync("HNOSUCHCODE")).Should().BeNull();
        (await _lookup.FindIssuedTicketAsync(" ")).Should().BeNull();
    }

    [HumansTheory]
    [InlineData((int)TicketCheckoutTicketState.Valid, false, true, false)]
    [InlineData((int)TicketCheckoutTicketState.Offered, false, false, true)]
    [InlineData((int)TicketCheckoutTicketState.Offered, true, true, false)]
    [InlineData((int)TicketCheckoutTicketState.Resold, false, false, false)]
    [InlineData((int)TicketCheckoutTicketState.Void, false, false, false)]
    public async Task Gate_OfferedOrVoidTicket_IsRefused(
        int state, bool salesClosed, bool valid, bool inQueue)
    {
        var ticket = AddTicket(holder: BuyerId, state: (TicketCheckoutTicketState)state);
        if (salesClosed)
            Ticketing.Mode = TicketSalesMode.Closed;

        var found = await _lookup.FindIssuedTicketAsync(ticket.Barcode);

        found!.IsValid.Should().Be(valid);
        found.InResaleQueue.Should().Be(inQueue);
    }

    [HumansFact]
    public async Task Gate_ChildOfOfferedAdult_IsRefused()
    {
        var adult = AddTicket(holder: BuyerId, state: TicketCheckoutTicketState.Offered);
        var child = AddTicket(TicketHolderKind.Child, parent: adult.Id);

        var found = await _lookup.FindIssuedTicketAsync(child.Barcode);
        found!.IsValid.Should().BeFalse();
        found.InResaleQueue.Should().BeTrue();

        Ticketing.Mode = TicketSalesMode.Closed;
        (await _lookup.FindIssuedTicketAsync(child.Barcode))!.IsValid.Should().BeTrue();
    }

    [HumansFact]
    public async Task Gate_ChildTicket_TakesAdultsEarlyEntry()
    {
        var adult = AddTicket(holder: BuyerId);
        var child = AddTicket(TicketHolderKind.Child, parent: adult.Id);

        var found = await _lookup.FindIssuedTicketAsync(child.Barcode);

        found!.HolderUserId.Should().BeNull();
        found.EntryUserId.Should().Be(BuyerId);
        found.TicketLabel.Should().Be("Child · Wave 1");
    }

    [HumansFact]
    public async Task Gate_NameSearch_ListsIssuedTickets()
    {
        var adult = AddTicket(holder: BuyerId);
        var child = AddTicket(TicketHolderKind.Child, parent: adult.Id);
        var gone = AddTicket(holder: BuyerId, state: TicketCheckoutTicketState.Void);

        var all = await _lookup.GetIssuedTicketsForEventAsync(Event.Id);

        all.Select(t => t.Id).Should().BeEquivalentTo([adult.Id, child.Id, gone.Id]);
        all.Single(t => t.Id == child.Id).EntryUserId.Should().Be(BuyerId);
        all.Single(t => t.Id == gone.Id).IsValid.Should().BeFalse();
        (await _lookup.GetIssuedTicketsForEventAsync(Guid.NewGuid())).Should().BeEmpty();
    }
}
