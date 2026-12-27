using Humans.Base.Models;
using NodaTime;

namespace Humans.Events.Domain;

internal sealed class EventGuideSettings
{
    public Guid Id { get; init; }

    /// <summary>Settings' event row, for shared date and time zone context.</summary>
    public Guid EventSettingsId { get; set; }

    /// <summary>Gates new submissions and bulk upload. Both dates are always set.</summary>
    public OpenWindow SubmissionWindow { get; set; } = new();

    /// <summary>When the guide goes live to attendees.</summary>
    public Instant GuidePublishAt { get; set; }

    /// <summary>Maximum events in the printed programme.</summary>
    public int MaxPrintSlots { get; set; }
    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }
}
