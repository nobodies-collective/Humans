using NodaTime;

namespace Humans.Finance.Domain;

/// <summary>Retired: nothing reads or writes it. Mapped until a separate change drops its table.</summary>
internal sealed class DailyAccountDifference
{
    public LocalDate Date { get; init; }
    public decimal Difference { get; set; }
    public Instant RecordedAt { get; set; }
}
