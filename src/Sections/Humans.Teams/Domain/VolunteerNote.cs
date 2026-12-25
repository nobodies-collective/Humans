using NodaTime;

namespace Humans.Teams.Domain;

/// <summary>What a team's coordinators wrote about a volunteer for one event. Never edited.</summary>
internal sealed class VolunteerNote
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TeamId { get; init; }
    public Team Team { get; init; } = null!;
    /// <summary>The volunteer the note is about.</summary>
    public Guid UserId { get; set; }
    public Guid EventSettingsId { get; init; }
    public string Text { get; init; } = string.Empty;
    public Instant CreatedAt { get; init; }
    public Guid CreatedByUserId { get; init; }
}
