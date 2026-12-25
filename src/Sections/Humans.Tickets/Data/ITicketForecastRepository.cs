using Humans.Base.Interfaces.Repositories;
using Humans.Tickets.Domain.Forecast;

namespace Humans.Tickets.Data;

internal interface ITicketForecastRepository : IRepository
{
    Task<TicketForecast?> GetAsync(Guid id, CancellationToken ct = default);

    Task<TicketForecast?> GetForEventAsync(Guid eventSettingsId, CancellationToken ct = default);

    /// <summary>Inserts or replaces the event's row.</summary>
    Task SaveAsync(TicketForecast forecast, CancellationToken ct = default);

    Task<IReadOnlyList<TicketForecastSnapshot>> GetSnapshotsAsync(Guid eventSettingsId, CancellationToken ct = default);

    /// <summary>Inserts the day, or replaces its numbers when it is already there.</summary>
    Task SaveSnapshotAsync(TicketForecastSnapshot snapshot, CancellationToken ct = default);
}
