using AwesomeAssertions;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Users.Contracts;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Checkout;

/// <summary>2027 checkout tickets keep their holders' EventParticipation in step.</summary>
public sealed class TicketCheckoutServiceParticipationTests : CheckoutServiceFixture
{
    [HumansFact]
    public async Task Issue_PaidOrder_RecordsTicketed()
    {
        await PaidAdultAsync();

        (await ParticipationOfAsync(BuyerId)).Should().BeEquivalentTo(new
        {
            Status = ParticipationStatus.Ticketed,
            Source = ParticipationSource.TicketSync,
        });
    }

    [HumansFact]
    public async Task Issue_NotAttendingDeclared_SupersedesDeclaration()
    {
        await Participations.DeclareNotAttendingAsync(BuyerId, Event.Id);

        await PaidAdultAsync();

        (await ParticipationOfAsync(BuyerId))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task Void_LastTicket_ClearsTicketed()
    {
        var adult = await PaidAdultAsync();
        (await ParticipationOfAsync(BuyerId)).Should().NotBeNull();

        (await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Stolen card", 0, Guid.NewGuid())).Refusal.Should().BeNull();

        (await ParticipationOfAsync(BuyerId)).Should().BeNull();
    }

    [HumansFact]
    public async Task Void_AttendedHolder_StaysAttended()
    {
        var adult = await PaidAdultAsync();
        await Participations.RecordParticipationAsync(BuyerId, Event.Id, ParticipationStatus.Attended, Now);

        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Stolen card", 0, Guid.NewGuid());
        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(BuyerId))!.Status.Should().Be(ParticipationStatus.Attended);
    }

    [HumansFact]
    public async Task Void_AdminBackfillRow_KeepsRow()
    {
        await Participations.BackfillParticipationsAsync(Event.Id, [(BuyerId, ParticipationStatus.Ticketed)], AdminId);
        var adult = await PaidAdultAsync();

        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Stolen card", 0, Guid.NewGuid());
        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(BuyerId)).Should().BeEquivalentTo(new
        {
            Status = ParticipationStatus.Ticketed,
            Source = ParticipationSource.AdminBackfill,
        });
    }

    [HumansFact]
    public async Task Sweep_UserDeclared_KeepsDeclaration()
    {
        var declared = Guid.NewGuid();
        await Participations.DeclareNotAttendingAsync(declared, Event.Id);
        await PaidAdultAsync();

        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(declared)).Should().BeEquivalentTo(new
        {
            Status = ParticipationStatus.NotAttending,
            Source = ParticipationSource.UserDeclared,
        });
    }

    [HumansFact]
    public async Task Restore_VoidedTicket_RecordsTicketed()
    {
        var adult = await PaidAdultAsync();
        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Wrong ticket", 0, Guid.NewGuid());

        (await Service.As(Caller, AdminId).RestoreTicketAsync(adult.Id, "Voided the wrong one")).Refusal.Should().BeNull();

        (await ParticipationOfAsync(BuyerId))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task Rename_ToAnotherPerson_MovesTicketed()
    {
        var adult = await PaidAdultAsync();
        var newHolder = Guid.NewGuid();
        Provisioning.FindOrCreateUserByEmailAsync("cy@example.com", null, ContactSource.Manual, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(newHolder, Created: true));

        (await Service.As(Caller, AdminId).RenameTicketAsync(adult.Id, "Cy", "cy@example.com", "Gave it to a friend", false))
            .Refusal.Should().BeNull();

        (await ParticipationOfAsync(BuyerId)).Should().BeNull();
        (await ParticipationOfAsync(newHolder))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task Resale_Sold_MovesTicketed()
    {
        await OfferedTicketAsync();
        (await ParticipationOfAsync(BuyerId))!.Status.Should().Be(ParticipationStatus.Ticketed, "an offered ticket is still held");

        await BuyPaidOrderAsync(Buy(), OtherBuyerId);

        (await ParticipationOfAsync(BuyerId)).Should().BeNull();
        (await ParticipationOfAsync(OtherBuyerId))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task Companion_Issued_RecordsCompanionTicketed()
    {
        var adult = await PaidAdultAsync();
        var companion = Human("cy@example.com", "Cy", "Ruiz");

        (await Service.As(Caller, AdminId).IssueCompanionAsync(adult.Id, "Cy Ruiz", "cy@example.com", "Carer", false)).Refusal.Should().BeNull();

        (await ParticipationOfAsync(companion))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task CancelEvent_Swept_ClearsTicketed()
    {
        await PaidAdultAsync();

        await Service.As(Caller, AdminId).CancelEventAsync(Ticketing.Id, "Storm");
        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(BuyerId)).Should().BeNull();
    }

    [HumansFact]
    public async Task Erasure_TicketsVoided_RetainsParticipation()
    {
        await PaidAdultAsync();
        Resolved[BuyerId] = UserInfo.Create(new User { Id = BuyerId, State = UserState.Deleted }, [], [], null);

        await Service.EraseForUserAsync(BuyerId, CancellationToken.None);
        await Service.ReconcileOpenOrdersAsync();

        Repo.Tickets.Should().OnlyContain(t => t.State == TicketCheckoutTicketState.Void);
        (await ParticipationOfAsync(BuyerId))!.Status.Should().Be(ParticipationStatus.Ticketed);
    }

    [HumansFact]
    public async Task Sweep_MergedAwayHolder_RecordsSurvivor()
    {
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        Resolved[mergedAway] = UserInfo.Create(new User { Id = survivor, BurnerName = "Moth" }, [], [], null);
        AddTicket(holder: mergedAway);

        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(survivor))!.Status.Should().Be(ParticipationStatus.Ticketed);
        (await ParticipationOfAsync(mergedAway)).Should().BeNull();
    }

    [HumansFact]
    public async Task Sweep_MissedReconcile_Heals()
    {
        var holder = Guid.NewGuid();
        var stale = Guid.NewGuid();
        AddTicket(holder: holder);
        AddTicket(holder: stale, state: TicketCheckoutTicketState.Void);
        await Participations.RecordParticipationAsync(stale, Event.Id, ParticipationStatus.Ticketed, null);

        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(holder))!.Status.Should().Be(ParticipationStatus.Ticketed);
        (await ParticipationOfAsync(stale)).Should().BeNull();
    }

    [HumansFact]
    public async Task Sweep_NoCheckoutTickets_KeepsParticipation()
    {
        var otherHolder = Guid.NewGuid();
        await Participations.RecordParticipationAsync(otherHolder, Event.Id, ParticipationStatus.Ticketed, null);
        AddTicket(holder: BuyerId);

        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(otherHolder)).Should().BeEquivalentTo(new
        {
            Status = ParticipationStatus.Ticketed,
            Source = ParticipationSource.TicketSync,
        });
    }

    [HumansFact]
    public async Task Void_HistoricalVendorTicket_ClearsCheckoutParticipation()
    {
        HoldingsInner.GetUserTicketHoldingsAsync(BuyerId, Arg.Any<CancellationToken>())
            .Returns(new UserTicketHoldings(0, [new UserTicketHoldingRow("Sparky", null, TicketAttendeeStatus.Valid)]));
        (await Holdings.GetUserTicketHoldingsAsync(BuyerId)).Tickets.Should().ContainSingle();

        var adult = await PaidAdultAsync();

        await Service.As(Caller, AdminId).VoidTicketAsync(adult.Id, "Bought twice", 0, Guid.NewGuid());
        await Service.ReconcileOpenOrdersAsync();

        (await ParticipationOfAsync(BuyerId)).Should().BeNull();
    }
}
