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
    public async Task ErasePiiForUserAsync_OneParty_KeepsTheOthersWords(string erased, string reasonLeft)
    {
        var userId = Guid.NewGuid();
        TicketsDb.TicketTransferRequests.Add(new TicketTransferRequest
        {
            Id = Guid.NewGuid(),
            OriginalTicketAttendeeId = Guid.NewGuid(),
            SenderUserId = PersonAt(nameof(TicketTransferRequest.SenderUserId)),
            ReceiverUserId = PersonAt(nameof(TicketTransferRequest.ReceiverUserId)),
            SenderReason = Reason,
        });
        await SaveAllAsync();

        await new TicketTransferRepository(TicketsDbFactory).ErasePiiForUserAsync(userId);

        var transfer = await TicketsDb.TicketTransferRequests.AsNoTracking().SingleAsync();
        transfer.SenderReason.Should().Be(reasonLeft, "a living sender's own words stay");

        Guid PersonAt(string column) =>
            string.Equals(column, erased, StringComparison.Ordinal) ? userId : Guid.NewGuid();
    }
}
