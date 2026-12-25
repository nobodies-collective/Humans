using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Contracts;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>Several requests for the same ticket at the same moment.</summary>
public sealed class TicketRaceTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Buy_LastTicketAtOnce_SellsOne()
    {
        var settingsId = await OpenSalesAsync(t => t.Capacity = 1);
        var buyers = await MembersAsync();

        await Task.WhenAll(buyers.Select(b => PostBuyAsync(b, settingsId)));

        Stripe.Sessions.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Buy_FormPostedTwice_OpensOneOrder()
    {
        var settingsId = await OpenSalesAsync();
        var buyer = await Money.CreateMemberAsync("Ana");
        await buyer.TokenAsync();

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PostBuyAsync(buyer, settingsId)));

        Stripe.Sessions.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Buy_OneOfferAtOnce_ReservesItOnce()
    {
        var settingsId = await OpenSalesAsync(t => t.Capacity = 1);
        var holder = await Money.CreateMemberAsync("Zoe");
        await OfferForResaleAsync(holder, (await AdultTicketAsync(await BuyAsync(holder, settingsId))).Id);
        var buyers = await MembersAsync();

        await Task.WhenAll(buyers.Select(b => PostBuyAsync(b, settingsId)));

        Stripe.Sessions.Should().HaveCount(2, "the holder's own order and one buyer's");
    }

    [HumansFact]
    public async Task Offer_PostedTwice_OffersOnce()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var ticket = await AdultTicketAsync(await BuyAsync(holder, settingsId));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => holder.PostAsync($"/Tickets/Buy/Mine/{ticket.Id}/Offer")));

        (await FromTicketsAsync(r => r.GetOffersForSettingsAsync(settingsId))).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Refund_ManyFormsAtOnce_NeverExceedsTicketMoney()
    {
        var settingsId = await OpenSalesAsync();
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var orderId = await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId, ("donation", "300"));
        await team.TokenAsync();

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => team.PostAsync(
            $"/Tickets/Admin/Sales/Order/{orderId}/Refund", ("amount", "145.00"), ("reason", "Cannot come"),
            ("refundId", Guid.NewGuid().ToString()))));

        Stripe.Refunds.Sum(r => r.AmountMinor).Should().Be(WavePrice);
    }

    [HumansFact]
    public async Task Companion_MidCheckout_IsRefused()
    {
        var settingsId = await OpenSalesAsync();
        var holder = await Money.CreateMemberAsync("Ana");
        var companion = await Money.CreateMemberAsync("Bea");
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        var parent = await AdultTicketAsync(await BuyAsync(holder, settingsId));
        var unpaid = await CheckOutAsync(companion, settingsId);

        await team.PostAsync($"/Tickets/Admin/Sales/Order/{parent.OrderId}/Ticket/{parent.Id}/Companion",
            ("holderName", companion.LegalName), ("holderEmail", companion.Email), ("reason", "Needs a carer"));
        await PayAsync(unpaid);

        (await FromTicketsAsync(r => r.GetTicketsForHolderAsync(companion.Id))).Should().ContainSingle(t => t.IsHeld);
    }

    private async Task<IReadOnlyList<TestMember>> MembersAsync()
    {
        var members = new List<TestMember>();
        foreach (var name in (string[])["Ana", "Bea", "Cleo", "Dora", "Elsa", "Flor"])
        {
            members.Add(await Money.CreateMemberAsync(name));
            // Warm the sign-in, so only the purchases race.
            await members[^1].TokenAsync();
        }
        return members;
    }
}
