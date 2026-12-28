using NodaTime;

namespace Humans.Tickets.Domain.Forecast;

/// <summary>One event's attendance forecast. Its <see cref="Id"/> is the secret in the shared link.</summary>
internal sealed class TicketForecast
{
    public Guid Id { get; init; }

    /// <summary>The Settings event; unique.</summary>
    public Guid EventSettingsId { get; init; }

    /// <summary>Set by hand together with <see cref="OverrideHigh"/>; while set, new days show it instead of the model's range.</summary>
    public int? OverrideLow { get; set; }

    public int? OverrideHigh { get; set; }
}

/// <summary>
/// What the forecast said on one day. A past day is never recalculated, so the history survives a change of model.
/// </summary>
internal sealed class TicketForecastSnapshot
{
    public Guid Id { get; init; }

    /// <summary>The Settings event; unique with <see cref="Date"/>.</summary>
    public Guid EventSettingsId { get; init; }

    /// <summary>In the event's time zone.</summary>
    public LocalDate Date { get; init; }

    /// <summary>Tickets held that day, children and companions included.</summary>
    public int Sold { get; set; }

    public int Low { get; set; }

    public int High { get; set; }

    /// <summary>The <c>ITicketForecastModel.Key</c> behind the range; null when it was set by hand.</summary>
    public string? ModelKey { get; set; }
}
