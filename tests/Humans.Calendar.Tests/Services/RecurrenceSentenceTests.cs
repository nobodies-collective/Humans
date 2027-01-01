using AwesomeAssertions;
using Humans.Base.Extensions;
using Humans.Calendar.Services;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Calendar.Tests.Services;

public sealed class RecurrenceSentenceTests
{
    [HumansTheory]
    [Xunit.InlineData("en", "FREQ=WEEKLY;BYDAY=TU", "Recurs every Tuesday")]
    [Xunit.InlineData("en", "FREQ=WEEKLY", "Recurs every Tuesday")]
    [Xunit.InlineData("en", "FREQ=WEEKLY;BYDAY=TH,MO,TU", "Recurs every Monday, Tuesday and Thursday")]
    [Xunit.InlineData("en", "FREQ=WEEKLY;INTERVAL=2;BYDAY=TU", "Recurs every 2 weeks on Tuesday")]
    [Xunit.InlineData("en", "FREQ=MONTHLY;BYDAY=1TU", "Recurs every month, on the first Tuesday")]
    [Xunit.InlineData("en", "FREQ=MONTHLY;BYMONTHDAY=2", "Recurs every month, on day 2")]
    [Xunit.InlineData("en", "FREQ=DAILY;UNTIL=20260630T235959", "Recurs every day until Jun 30, 2026")]
    [Xunit.InlineData("es", "FREQ=WEEKLY;BYDAY=TU", "Se repite cada martes")]
    public void Describe_Rule_ReadsAsSentence(string language, string rule, string expected)
    {
        using var culture = new CultureScope(language);
        var localizer = new StringLocalizer<CalendarResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance));

        RecurrenceSentence.Describe(rule, new LocalDate(2026, 6, 2), localizer).Should().Be(expected);
    }
}
