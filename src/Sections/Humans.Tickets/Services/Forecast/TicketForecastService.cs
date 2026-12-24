using Humans.Audit.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Domain.Forecast;
using Humans.Tickets.Services.Checkout;
using NodaTime;

namespace Humans.Tickets.Services.Forecast;

/// <summary>Predicts how many people an event ends up with, one stored day at a time.</summary>
internal sealed class TicketForecastService(
    ITicketForecastRepository repository,
    ITicketCheckoutService checkout,
    ITicketForecastModel model,
    ISettingsService settings,
    TicketsCaller ticketsCaller,
    IAuditLogService auditLog,
    IClock clock)
{
    /// <summary>Adds today to the forecast of every event that is selling; returns how many.</summary>
    public async Task<int> TakeSnapshotsAsync(CancellationToken ct = default)
    {
        var taken = 0;
        foreach (var ticketing in await checkout.ListTicketingSettingsAsync(ct))
        {
            var forecast = await repository.GetForEventAsync(ticketing.EventSettingsId, ct);
            if (await PredictTodayAsync(ticketing, forecast, ct) is not { } today)
                continue;
            // The day first: a forecast always has at least one.
            await repository.SaveSnapshotAsync(today, ct);
            if (forecast is null)
                await repository.SaveAsync(new TicketForecast { Id = Guid.NewGuid(), EventSettingsId = ticketing.EventSettingsId }, ct);
            taken++;
        }
        return taken;
    }

    /// <summary>For anyone with the link, so without the tickets sold and rounded to hundreds. Null when the link names no forecast, or its event was deleted.</summary>
    public async Task<ForecastHistory?> GetByLinkAsync(Guid forecastId, CancellationToken ct = default) =>
        await repository.GetAsync(forecastId, ct) is { } forecast ? await HistoryAsync(forecast, forPublic: true, ct) : null;

    /// <summary>With the tickets sold, which only ticket administrators may see. Null until the event has its first day.</summary>
    public async Task<ForecastHistory?> GetForEventAsync(Guid eventSettingsId, CancellationToken ct = default) =>
        await repository.GetForEventAsync(eventSettingsId, ct) is { } forecast ? await HistoryAsync(forecast, forPublic: false, ct) : null;

    /// <summary>True when an event with a forecast gets no more days, so its range can no longer be set.</summary>
    public async Task<bool> HasEndedAsync(TicketingSettings ticketing, CancellationToken ct = default) =>
        await PredictTodayAsync(ticketing, null, ct) is null;

    /// <summary>The range set by hand shows from today until it is removed.</summary>
    public Task<CheckoutMutationResult> SetOverrideAsync(Guid settingsId, int low, int high, CancellationToken ct = default) =>
        ChangeOverrideAsync(settingsId, low, high, FormattableString.Invariant($"Attendance forecast set by hand to {low}-{high}."), ct);

    /// <summary>Today goes back to the model's range; earlier days keep what they showed.</summary>
    public Task<CheckoutMutationResult> RemoveOverrideAsync(Guid settingsId, CancellationToken ct = default) =>
        ChangeOverrideAsync(settingsId, null, null, "Attendance forecast set by hand was removed.", ct);

    private async Task<CheckoutMutationResult> ChangeOverrideAsync(
        Guid settingsId, int? low, int? high, string auditText, CancellationToken ct)
    {
        var actorUserId = await ticketsCaller.RequireTicketsAdminAsync(ct);
        if (low < 0 || low > high)
            return new("The lowest number cannot be above the highest, or below zero.");
        if (await checkout.GetTicketingSettingsAsync(settingsId, ct) is not { } ticketing
            || await repository.GetForEventAsync(ticketing.EventSettingsId, ct) is not { } forecast)
            return new("This event has no forecast yet.");

        forecast.OverrideLow = low;
        forecast.OverrideHigh = high;
        if (await PredictTodayAsync(ticketing, forecast, ct) is not { } today)
            return new("The forecast has ended.");

        await repository.SaveAsync(forecast, ct);
        await repository.SaveSnapshotAsync(today, ct);
        await auditLog.LogAsync(TicketsAuditActions.TicketForecastOverrideSet, nameof(TicketForecast), forecast.Id, auditText, actorUserId);
        return CheckoutMutationResult.Ok;
    }

    /// <summary>Null before sales open, once the gates are open, and for a cancelled or deleted event.</summary>
    private async Task<TicketForecastSnapshot?> PredictTodayAsync(
        TicketingSettings ticketing, TicketForecast? forecast, CancellationToken ct)
    {
        if (ticketing.CancelledAt is not null
            || await settings.GetEventSettingsByIdAsync(ticketing.EventSettingsId, ct) is not { } eventInfo
            || eventInfo.Status == EventSettingsStatus.Deleted)
            return null;

        var zone = eventInfo.TimeZone;
        var today = clock.GetCurrentInstant().InZone(zone).Date;
        var issued = await checkout.GetTicketsForSettingsAsync(ticketing.Id, ct);
        var tickets = issued.Where(t => t.State != TicketCheckoutTicketState.Void).ToList();
        if (today > eventInfo.GateOpeningDate || (tickets.Count == 0 && ticketing.Mode != TicketSalesMode.Open))
            return null;

        var sold = tickets.Count(t => t.IsHeld);
        var salesEnd = ticketing.SalesCloseAt?.InZone(zone).Date is { } close && close < eventInfo.GateOpeningDate
            ? close
            : eventInfo.GateOpeningDate;
        // Stored days and voided tickets count too, so a first sale or a refund never moves the start.
        var salesStart = (await repository.GetSnapshotsAsync(ticketing.EventSettingsId, ct)).Select(s => s.Date)
            .Concat(issued.Select(t => t.IssuedAt.InZone(zone).Date))
            .Append(today).Min();

        // Resale moves tickets between people, so nobody is added once only resale sells.
        var elapsed = ticketing.Mode == TicketSalesMode.ResaleOnly || today >= salesEnd
            ? 1
            : (double)Period.DaysBetween(salesStart, today) / Period.DaysBetween(salesStart, salesEnd);
        var predicted = model.Predict(new ForecastInput(sold, ticketing.Capacity, elapsed));
        var byHand = forecast is { OverrideLow: { } low, OverrideHigh: { } high }
            ? new ForecastRange(Math.Max(low, sold), Math.Max(high, sold))
            : null;
        return new TicketForecastSnapshot
        {
            Id = Guid.NewGuid(),
            EventSettingsId = ticketing.EventSettingsId,
            Date = today,
            Sold = sold,
            Low = (byHand ?? predicted).Low,
            High = (byHand ?? predicted).High,
            ModelKey = byHand is null ? model.Key : null,
        };
    }

    private async Task<ForecastHistory?> HistoryAsync(TicketForecast forecast, bool forPublic, CancellationToken ct)
    {
        if (await settings.GetEventSettingsByIdAsync(forecast.EventSettingsId, ct) is not { } eventInfo
            || eventInfo.Status == EventSettingsStatus.Deleted)
            return null;
        return new ForecastHistory(
            forecast, eventInfo.EventName, eventInfo.GateOpeningDate,
            [.. (await repository.GetSnapshotsAsync(forecast.EventSettingsId, ct)).OrderBy(s => s.Date)
                .Select(s => forPublic
                    ? new ForecastDay(s.Date, Hundreds(s.Low), Hundreds(s.High), s.ModelKey, null)
                    : new ForecastDay(s.Date, s.Low, s.High, s.ModelKey, s.Sold))]);
    }

    // The formula is public, so an exact range would give the tickets sold away.
    private static int Hundreds(int people) => (int)Math.Round(people / 100.0, MidpointRounding.AwayFromZero) * 100;
}

/// <summary>An event's forecast with every day it has, oldest first and never empty.</summary>
internal sealed record ForecastHistory(
    TicketForecast Forecast, string EventName, LocalDate GateOpeningDate, IReadOnlyList<ForecastDay> Days)
{
    public ForecastDay Latest => Days[^1];
}

/// <summary><paramref name="ModelKey"/> is null for a range set by hand; <paramref name="Sold"/> is null for the public.</summary>
internal sealed record ForecastDay(LocalDate Date, int Low, int High, string? ModelKey, int? Sold);
