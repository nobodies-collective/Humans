using NodaTime;

namespace Humans.Roles.Domain;

/// <summary>One person stepping down from one role, and what they leave for whoever comes next.</summary>
internal sealed class RoleHandover
{
    public const int AnswerMaxLength = 2000;

    public Guid Id { get; init; }

    public Guid RoleId { get; init; }

    /// <summary>Who steps down.</summary>
    public Guid UserId { get; set; }

    public Instant StartedAt { get; init; }

    /// <summary>The day they stop, in the organisation's time zone.</summary>
    public LocalDate StopsOn { get; init; }

    /// <summary>When they left the role; null while they still hold it.</summary>
    public Instant? FreedAt { get; set; }

    /// <summary>Not asked and not told.</summary>
    public Guid? SuggestedUserId { get; set; }

    public string? InProgress { get; set; }

    public string? WhereThingsAre { get; set; }

    public string? WhoToTalkTo { get; set; }

    public string? WishIdKnown { get; set; }

    public Instant? NoteFinishedAt { get; set; }

    /// <summary>They can't talk to the next person: the note has to do.</summary>
    public Instant? TalkDeclinedAt { get; set; }

    public Instant? CompletedAt { get; set; }

    public int RemindersSent { get; set; }
}
