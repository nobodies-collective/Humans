using Humans.Base.Interfaces.Repositories;
using Humans.Tickets.Domain;

namespace Humans.Tickets.Data;

/// <summary>
/// The retired transfer-request table: nothing creates requests any more, but its 2026 rows stay. Approved ones still
/// name who a voided ticket went to, and account merge and GDPR erasure still reach every row.
/// </summary>
internal interface ITicketTransferRepository : IRepository
{
    Task<IReadOnlyList<TicketTransferRequest>> GetApprovedAsync(CancellationToken ct = default);

    /// <summary>Every request the user sent or was to receive.</summary>
    Task<IReadOnlyList<TicketTransferRequest>> GetForUserAsync(Guid userId, CancellationToken ct = default);

    Task ReassignUserAsync(Guid sourceUserId, Guid targetUserId, CancellationToken ct = default);

    /// <summary>
    /// Clears the admin notes on every request naming the user. Their own reason as sender is cleared and their
    /// snapshot as receiver tombstoned; another living person's reason stays.
    /// </summary>
    Task<int> ErasePiiForUserAsync(Guid userId, CancellationToken ct = default);
}
