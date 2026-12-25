using Humans.Base.Attributes;
using Humans.Base.Interfaces;
using Humans.Tickets.Data;
using Humans.Tickets.Domain;
using Humans.Tickets.Services.Stores;

namespace Humans.Tickets.Services.Demo;

/// <summary>
/// Fills the Ticket Tailor archive of a demo host. The app itself only reads it, since that import is retired.
/// Checks no permission: only the demo story may call it.
/// </summary>
[InternalContract]
internal interface ITicketArchiveDemoWrites : IApplicationService
{
    /// <summary>The event every demo order belongs to, which tells them from real history.</summary>
    internal const string VendorEventId = "ev_demo";

    /// <summary>True for an empty archive too, unless an import once ran.</summary>
    Task<bool> HoldsOnlyDemoOrdersAsync(CancellationToken ct = default);

    Task<bool> HasOrderAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(IReadOnlyList<TicketOrder> orders, CancellationToken ct = default);
}

internal sealed class TicketArchiveDemoWrites(ITicketRepository repository, CachingTicketQueryService reads) : ITicketArchiveDemoWrites
{
    public async Task<bool> HoldsOnlyDemoOrdersAsync(CancellationToken ct = default) =>
        (await repository.GetSyncStateAsync(ct))?.VendorEventId is null or "" or ITicketArchiveDemoWrites.VendorEventId
        && (await repository.GetAllOrdersWithAttendeesAsync(ct)).All(o =>
            string.Equals(o.VendorEventId, ITicketArchiveDemoWrites.VendorEventId, StringComparison.Ordinal));

    public async Task<bool> HasOrderAsync(Guid id, CancellationToken ct = default) =>
        (await repository.GetAllOrdersWithAttendeesAsync(ct)).Any(o => o.Id == id);

    public async Task AddAsync(IReadOnlyList<TicketOrder> orders, CancellationToken ct = default)
    {
        await repository.AddArchivedOrdersAsync(ITicketArchiveDemoWrites.VendorEventId, orders, ct);
        reads.InvalidateArchive();
    }
}
