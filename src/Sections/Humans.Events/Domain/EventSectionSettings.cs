using Humans.Base.Models;
using NodaTime;

namespace Humans.Events.Domain;

/// <summary>One row, created by the first save. Not tied to an event: it switches the section, not a guide.</summary>
internal sealed class EventSectionSettings
{
    public Guid Id { get; init; }

    /// <summary>When Events exists for anyone: pages, menu, search and API.</summary>
    public OpenWindow OpenWindow { get; set; } = new();

    public Instant UpdatedAt { get; set; }
}
