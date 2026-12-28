namespace Humans.Tickets.Services.Forecast;

/// <summary>
/// Divides the tickets sold by the largest and smallest share of all sales that could plausibly be done by now. Without
/// prior years those shares are two assumed curves; once prior-year curves exist, a model takes the shares from them.
/// </summary>
internal sealed class SalesWindowForecastModel : ITicketForecastModel
{
    /// <summary>An opening rush sells at most this share of the final number.</summary>
    private const double OpeningRush = 0.25;

    public string Key => "sales-window-1";

    public ForecastRange Predict(ForecastInput input)
    {
        if (input.WindowElapsed >= 1)
            return new(input.Sold, input.Sold);
        var most = Math.Max(input.Capacity, input.Sold);
        if (input.Sold == 0 || input.WindowElapsed <= 0)
            return new(Math.Min(Math.Max(input.Sold, 1), most), most);

        // Early buyers: most tickets go in the first half. Late buyers: half the window sells a quarter.
        var largestShare = Math.Max(OpeningRush, Math.Pow(input.WindowElapsed, 2.0 / 3));
        var smallestShare = Math.Pow(input.WindowElapsed, 2);
        return new(
            (int)Math.Min(most, Math.Round(input.Sold / largestShare)),
            (int)Math.Min(most, Math.Round(input.Sold / smallestShare)));
    }
}
