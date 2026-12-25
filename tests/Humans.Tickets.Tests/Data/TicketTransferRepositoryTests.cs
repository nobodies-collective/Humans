using AwesomeAssertions;
using Humans.Tickets.Data;
using Humans.Tickets.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Humans.Tickets.Tests.Data;

public sealed class TicketTransferRepositoryTests : TicketsTestHarness
{
    private const string Reason = "I can't come";

    [HumansTheory]
    [InlineData(nameof(TicketTransferRequest.SenderUserId), "")]
    [InlineData(nameof(TicketTransferRequest.ReceiverUserId), Reason)]
    [InlineData(nameof(TicketTransferRequest.DecidedByUserId), Reason)]
    public async Task ErasePiiForUserAsync_AnyParty_ClearsAdminNotes(string erased, string reasonLeft)
    {
        var userId = Guid.NewGuid();
        TicketsDb.TicketTransferRequests.Add(new TicketTransferRequest
        {
            Id = Guid.NewGuid(),
            OriginalTicketAttendeeId = Guid.NewGuid(),
            SenderUserId = PersonAt(nameof(TicketTransferRequest.SenderUserId)),
            ReceiverUserId = PersonAt(nameof(TicketTransferRequest.ReceiverUserId)),
            DecidedByUserId = PersonAt(nameof(TicketTransferRequest.DecidedByUserId)),
            SenderReason = Reason,
            AdminNotes = "Ana asked for Nova",
        });
        await SaveAllAsync();

        await new TicketTransferRepository(TicketsDbFactory).ErasePiiForUserAsync(userId);

        var transfer = await TicketsDb.TicketTransferRequests.AsNoTracking().SingleAsync();
        transfer.AdminNotes.Should().BeNull();
        transfer.SenderReason.Should().Be(reasonLeft, "a living sender's own words stay");

        Guid PersonAt(string column) =>
            string.Equals(column, erased, StringComparison.Ordinal) ? userId : Guid.NewGuid();
    }
}
