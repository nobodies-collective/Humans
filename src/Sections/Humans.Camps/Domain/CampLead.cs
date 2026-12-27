using NodaTime;

namespace Humans.Camps.Domain;

/// <summary>One human leading one camp, in every season it has.</summary>
internal sealed class CampLead
{
    public Guid Id { get; init; }

    public Guid CampId { get; init; }
    public Camp Camp { get; set; } = null!;

    public Guid UserId { get; init; }

    public Instant AssignedAt { get; init; }

    public Guid AssignedByUserId { get; init; }
}
