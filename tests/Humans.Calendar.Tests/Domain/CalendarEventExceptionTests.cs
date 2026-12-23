using AwesomeAssertions;
using NodaTime;
using Humans.Calendar.Domain;

namespace Humans.Calendar.Tests.Domain;

public class CalendarEventExceptionTests
{
    private static readonly Instant When = Instant.FromUtc(2026, 2, 10, 18, 0);

    [HumansFact]
    public void HasChanges_Empty_ReturnsFalse()
    {
        var ex = new CalendarEventException
        {
            OriginalOccurrenceStartUtc = When,
            IsCancelled = false,
        };

        var hasChanges = ex.HasChanges();

        hasChanges.Should().BeFalse();
    }

    [HumansFact]
    public void HasChanges_Cancelled_ReturnsTrue()
    {
        var ex = new CalendarEventException
        {
            OriginalOccurrenceStartUtc = When,
            IsCancelled = true,
        };

        var hasChanges = ex.HasChanges();

        hasChanges.Should().BeTrue();
    }

    [HumansFact]
    public void HasChanges_Override_ReturnsTrue()
    {
        var ex = new CalendarEventException
        {
            OriginalOccurrenceStartUtc = When,
            IsCancelled = false,
            OverrideTitle = "Moved!",
        };

        var hasChanges = ex.HasChanges();

        hasChanges.Should().BeTrue();
    }
}
