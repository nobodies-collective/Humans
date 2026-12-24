using AwesomeAssertions;
using Xunit;
using Humans.Tickets.Services.Forecast;

namespace Humans.Tickets.Tests.Services.Forecast;

public class SalesWindowForecastModelTests
{
    private readonly SalesWindowForecastModel _model = new();

    [HumansTheory]
    [InlineData(0)]
    [InlineData(200)]
    public void Predict_FirstDay_SpansUpToCapacity(int sold)
    {
        _model.Predict(new ForecastInput(sold, 3000, 0)).Should().Be(new ForecastRange(Math.Max(sold, 1), 3000));
    }

    [HumansFact]
    public void Predict_FewSoldEarly_StaysNearlyAsWide()
    {
        // 100 sold 20 days into a 150-day window: the issue asks for roughly 400 to 3000.
        var range = _model.Predict(new ForecastInput(100, 3000, 20 / 150.0));

        range.Low.Should().BeInRange(350, 450);
        range.High.Should().Be(3000);
    }

    [HumansFact]
    public void Predict_SteadySales_NarrowsToTheNumberSold()
    {
        var widths = new[] { 0.25, 0.5, 0.75, 0.9, 1 }
            .Select(elapsed => _model.Predict(new ForecastInput((int)(1800 * elapsed), 3000, elapsed)))
            .Select(range => range.High - range.Low).ToList();

        widths.Should().BeInDescendingOrder().And.EndWith(0);
    }

    [HumansTheory]
    [InlineData(0)]
    [InlineData(200)]
    public void Predict_SalesOver_IsTheNumberSold(int sold)
    {
        _model.Predict(new ForecastInput(sold, 3000, 1)).Should().Be(new ForecastRange(sold, sold));
    }

    [HumansFact]
    public void Predict_SoldPastCapacity_NeverGoesBelowSold()
    {
        _model.Predict(new ForecastInput(3001, 3000, 0.5)).Should().Be(new ForecastRange(3001, 3001));
    }
}
