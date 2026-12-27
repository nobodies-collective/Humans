using Humans.Base.Data;
using Humans.Tickets.Domain.Forecast;
using Microsoft.EntityFrameworkCore;

namespace Humans.Tickets.Data;

internal sealed class TicketForecastRepository(IDbContextFactory<TicketsDbContext> factory)
    : SectionRepository<TicketsDbContext>(factory), ITicketForecastRepository
{
    public Task<TicketForecast?> GetAsync(Guid id, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.TicketForecasts.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct), ct);

    public Task<TicketForecast?> GetForEventAsync(Guid eventSettingsId, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.TicketForecasts.AsNoTracking().FirstOrDefaultAsync(f => f.EventSettingsId == eventSettingsId, ct), ct);

    public async Task SaveAsync(TicketForecast forecast, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        if (await ctx.TicketForecasts.FirstOrDefaultAsync(f => f.EventSettingsId == forecast.EventSettingsId, ct) is { } tracked)
        {
            tracked.OverrideLow = forecast.OverrideLow;
            tracked.OverrideHigh = forecast.OverrideHigh;
        }
        else
        {
            ctx.TicketForecasts.Add(forecast);
        }
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TicketForecastSnapshot>> GetSnapshotsAsync(Guid eventSettingsId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.TicketForecastSnapshots.AsNoTracking()
            .Where(s => s.EventSettingsId == eventSettingsId)
            .ToListAsync(ct), ct);

    public async Task SaveSnapshotAsync(TicketForecastSnapshot snapshot, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        if (await ctx.TicketForecastSnapshots.FirstOrDefaultAsync(
                s => s.EventSettingsId == snapshot.EventSettingsId && s.Date == snapshot.Date, ct) is { } tracked)
        {
            tracked.Sold = snapshot.Sold;
            tracked.Low = snapshot.Low;
            tracked.High = snapshot.High;
            tracked.ModelKey = snapshot.ModelKey;
        }
        else
        {
            ctx.TicketForecastSnapshots.Add(snapshot);
        }
        await ctx.SaveChangesAsync(ct);
    }
}
