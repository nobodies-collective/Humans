using NodaTime;

namespace Humans.Gate.Domain;

/// <summary>Historical cutoff data retained from before Settings owned event opening times.</summary>
internal sealed class GateSettings
{
    public int Id { get; init; }

    public Instant GeneralEntryOpensAt { get; set; }
}
