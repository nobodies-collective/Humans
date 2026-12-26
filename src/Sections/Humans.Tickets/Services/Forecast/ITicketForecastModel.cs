namespace Humans.Tickets.Services.Forecast;

/// <summary>
/// The forecasting math. Changing it means registering another implementation under a new <see cref="Key"/>: days
/// already on the chart keep their numbers.
/// </summary>
internal interface ITicketForecastModel
{
    /// <summary>Stored on each day it predicted, at most 32 characters.</summary>
    string Key { get; }

    ForecastRange Predict(ForecastInput input);
}

/// <summary><paramref name="WindowElapsed"/> runs from 0 on the first day of sales to 1 when sales end.</summary>
internal sealed record ForecastInput(int Sold, int Capacity, double WindowElapsed);

/// <summary>The fewest and most people expected at the event.</summary>
internal sealed record ForecastRange(int Low, int High);
