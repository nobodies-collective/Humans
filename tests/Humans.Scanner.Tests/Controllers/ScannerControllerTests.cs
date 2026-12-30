using AwesomeAssertions;
using Humans.Consent.Contracts;
using Humans.EarlyEntry.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Scanner.Controllers;
using Humans.Scanner.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Scanner.Tests.Controllers;

public class ScannerControllerTests
{
    private static ScannerController NewController(
        ITicketService tickets,
        IEarlyEntryService? earlyEntry = null,
        IConsentService? consents = null,
        ISettingsService? burnSettings = null)
    {
        var ctrl = new ScannerController(
            tickets,
            earlyEntry ?? Substitute.For<IEarlyEntryService>(),
            consents ?? Substitute.For<IConsentService>(),
            burnSettings ?? Substitute.For<ISettingsService>());

        var services = new ServiceCollection();
        services.AddLogging();
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        ctrl.ControllerContext = new ControllerContext
        {
            HttpContext = http,
            ActionDescriptor = new ControllerActionDescriptor { ActionName = "Card" },
        };
        ctrl.TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>());
        return ctrl;
    }

    private static ITicketService TicketsWithAttendee(TicketAttendeeInfo attendee, bool isCurrentEvent = true)
    {
        var tickets = Substitute.For<ITicketService>();
        tickets.FindCurrentEventAttendeeByBarcodeAsync(attendee.Barcode, Arg.Any<CancellationToken>())
            .Returns(isCurrentEvent ? attendee : null);
        return tickets;
    }

    private static TicketAttendeeInfo Attendee(
        Guid? matchedUserId = null, TicketAttendeeStatus status = TicketAttendeeStatus.Valid) => new(
        Id: Guid.NewGuid(),
        AttendeeName: "Ada Lovelace",
        AttendeeEmail: "ada@example.com",
        TicketTypeName: "General Admission",
        Status: status,
        MatchedUserId: matchedUserId,
        Barcode: "xyz34Qy5");

    private static EventSettingsInfo ActiveBurn() => new(
        Id: Guid.NewGuid(),
        EventName: "Elsewhere",
        Year: 2026,
        TimeZoneId: "Europe/Madrid",
        GateOpeningDate: new LocalDate(2026, 6, 17),
        BuildStartOffset: -10,
        EventEndOffset: 5,
        StrikeEndOffset: 10,
        EarlyEntryCapacity: new Dictionary<int, int>(),
        BarriosEarlyEntryAllocation: null,
        EarlyEntryClose: null);

    [HumansFact]
    public async Task Card_MatchingBarcode_ReturnsFoundCard()
    {
        var tickets = TicketsWithAttendee(Attendee());
        var ctrl = NewController(tickets);

        var result = await ctrl.Card("xyz34Qy5");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Found.Should().BeTrue();
        vm.ScannedBarcode.Should().Be("xyz34Qy5");
        vm.TicketTypeName.Should().Be("General Admission");
        vm.Stub.Should().NotBeNull();
        vm.Stub!.AttendeeName.Should().Be("Ada Lovelace");
        vm.Stub.AttendeeEmail.Should().Be("ada@example.com");
        vm.Stub.Status.Should().Be(TicketAttendeeStatus.Valid);
    }

    [HumansFact]
    public async Task Card_VoidAttendeeWithTransfer_CarriesTransferFields()
    {
        var transferredAt = Instant.FromUtc(2026, 6, 5, 9, 0);
        var attendee = new TicketAttendeeInfo(
            Id: Guid.NewGuid(),
            AttendeeName: "Old Owner",
            AttendeeEmail: "old@example.com",
            TicketTypeName: "General Admission",
            Status: TicketAttendeeStatus.Void,
            MatchedUserId: null,
            Barcode: "vb1",
            TransferredToName: "Alice Receiver",
            TransferredAt: transferredAt);
        var tickets = TicketsWithAttendee(attendee);
        var ctrl = NewController(tickets);

        var result = await ctrl.Card("vb1");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Found.Should().BeTrue();
        vm.TransferredToName.Should().Be("Alice Receiver");
        vm.TransferredAt.Should().Be(transferredAt);
    }

    [HumansFact]
    public async Task Card_UnmatchedBarcode_ReturnsNotFoundCard()
    {
        var tickets = TicketsWithAttendee(Attendee());
        var ctrl = NewController(tickets);

        var result = await ctrl.Card("nope-0000");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Found.Should().BeFalse();
        vm.ScannedBarcode.Should().Be("nope-0000");
        vm.Stub.Should().BeNull();
    }

    [HumansFact]
    public async Task Card_PriorEventOrder_ReturnsNotFoundCard()
    {
        var tickets = TicketsWithAttendee(Attendee(), isCurrentEvent: false);
        var ctrl = NewController(tickets);

        var result = await ctrl.Card("xyz34Qy5");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Found.Should().BeFalse();
        vm.ScannedBarcode.Should().Be("xyz34Qy5");
    }

    [HumansTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Card_BlankBarcode_ReturnsNotFoundCardWithoutEcho(string? barcode)
    {
        var ctrl = NewController(TicketsWithAttendee(Attendee()));

        var result = await ctrl.Card(barcode);

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Found.Should().BeFalse();
        vm.ScannedBarcode.Should().BeNull();
    }

    [HumansFact]
    public async Task Card_NoMatchedUser_SkipsPerPersonEnrichment()
    {
        var tickets = TicketsWithAttendee(Attendee(matchedUserId: null));
        var earlyEntry = Substitute.For<IEarlyEntryService>();
        var consents = Substitute.For<IConsentService>();
        var ctrl = NewController(tickets, earlyEntry: earlyEntry, consents: consents);

        var result = await ctrl.Card("xyz34Qy5");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Stub!.EarlyEntryDate.Should().BeNull();
        vm.EarlyEntrySources.Should().BeNull();
        vm.CheckedInAt.Should().BeNull();
        vm.PendingConsents.Should().BeNull();
        await earlyEntry.DidNotReceive().GetForUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await consents.DidNotReceive().GetPendingDocumentNamesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await tickets.DidNotReceive().GetParticipationsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Card_MatchedUser_EnrichesCardWithDoorContext()
    {
        var userId = Guid.NewGuid();
        var checkedInAt = Instant.FromUtc(2026, 6, 17, 10, 30);
        var tickets = TicketsWithAttendee(Attendee(userId, TicketAttendeeStatus.CheckedIn));

        var earlyEntry = Substitute.For<IEarlyEntryService>();
        earlyEntry.GetForUserAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new EarlyEntryRosterRow(userId, new LocalDate(2026, 6, 15), ["Teams: Gate"], false));

        var consents = Substitute.For<IConsentService>();
        consents.GetPendingDocumentNamesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(["Privacy Policy", "Liability Waiver"]);

        var burnSettings = Substitute.For<ISettingsService>();
        var burn = ActiveBurn();
        burnSettings.GetActiveEventSettings().Returns(burn);

        tickets.GetParticipationsAsync(userId, Arg.Any<CancellationToken>()).Returns(
        [
            // A prior event's check-in must not leak into the current card.
            new EventParticipationInfo(userId, Guid.NewGuid(), ParticipationStatus.Attended, ParticipationSource.TicketSync,
                null, Instant.FromUtc(2025, 6, 18, 9, 0)),
            new EventParticipationInfo(userId, burn.Id, ParticipationStatus.Attended, ParticipationSource.TicketSync,
                null, checkedInAt),
        ]);

        var ctrl = NewController(tickets, earlyEntry, consents, burnSettings);

        var result = await ctrl.Card("xyz34Qy5");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.Stub!.EarlyEntryDate.Should().Be(new LocalDate(2026, 6, 15));
        vm.EarlyEntrySources.Should().Equal("Teams: Gate");
        vm.CheckedInAt.Should().Be(checkedInAt);
        vm.PendingConsents.Should().Equal("Liability Waiver", "Privacy Policy");
        vm.BurnTimeZone.Should().NotBeNull();
        vm.BurnTimeZone!.Id.Should().Be("Europe/Madrid");

    }

    [HumansFact]
    public async Task Card_AllConsentsSigned_PendingListIsEmpty()
    {
        var userId = Guid.NewGuid();
        var tickets = TicketsWithAttendee(Attendee(userId));
        var consents = Substitute.For<IConsentService>();
        consents.GetPendingDocumentNamesAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);

        var ctrl = NewController(tickets, consents: consents);

        var result = await ctrl.Card("xyz34Qy5");

        var vm = result.Should().BeOfType<PartialViewResult>().Subject
            .Model.Should().BeOfType<ScannerTicketCardViewModel>().Subject;
        vm.PendingConsents.Should().NotBeNull();
        vm.PendingConsents.Should().BeEmpty();
        // No active burn configured on the default substitute → no check-in lookup.
        vm.CheckedInAt.Should().BeNull();
    }
}
