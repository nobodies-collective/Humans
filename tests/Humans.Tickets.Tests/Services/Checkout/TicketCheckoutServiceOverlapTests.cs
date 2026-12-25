using AwesomeAssertions;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Users.Contracts;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Checkout;

/// <summary>Two requests at once, or a second one while the first is unpaid, for a ticket only one of them may have.</summary>
public sealed class TicketCheckoutServiceOverlapTests : CheckoutServiceFixture
{
    [HumansFact]
    public async Task Checkout_LastTicketTwiceAtOnce_SellsOne()
    {
        _ticketing.Capacity = 1;

        (await CheckOutTogetherAsync(_buyerId, _otherBuyerId)).Refusal.Should().Be("Tickets_Buy_SoldOut");

        _repo.Orders.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Checkout_FormSentTwice_OpensOneOrder()
    {
        (await CheckOutTogetherAsync(_buyerId, _buyerId)).Refusal.Should().Be("Tickets_Buy_AlreadyHolds");

        _repo.Orders.Should().ContainSingle();
    }

    [HumansFact]
    public async Task IssueCompanion_PersonMidCheckout_IsRefused()
    {
        var adult = await PaidAdultAsync();
        (await _service.StartCheckoutAsync(Buy(), _otherBuyerId)).Refusal.Should().BeNull();
        _provisioning.FindOrCreateUserByEmailAsync("bo@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(_otherBuyerId, Created: false));

        (await _service.As(Caller, _adminId).IssueCompanionAsync(adult.Id, "Bo Smith", "bo@example.com", "Carer", false)).Refusal
            .Should().Be("That person already holds a ticket for this event.");
    }

    [HumansFact]
    public async Task Restore_AdultHasNewCompanion_IsRefused()
    {
        var adult = await PaidAdultAsync();
        var first = AddTicket(TicketHolderKind.Companion, parent: adult.Id, state: TicketCheckoutTicketState.Void);
        AddTicket(TicketHolderKind.Companion, parent: adult.Id);

        (await _service.As(Caller, _adminId).RestoreTicketAsync(first.Id, "Voided the wrong one")).Refusal
            .Should().Be("The adult's ticket already has another companion.");
    }

    /// <summary>The second buyer's answer, asked for while the first buyer's order is still being saved.</summary>
    private async Task<StartCheckoutResult> CheckOutTogetherAsync(Guid firstId, Guid secondId)
    {
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repo.SavingOrder = saving;
        var first = _service.StartCheckoutAsync(Buy(), firstId);
        var second = _service.StartCheckoutAsync(Buy(), secondId);
        saving.SetResult();
        (await first).Refusal.Should().BeNull();
        return await second;
    }
}
