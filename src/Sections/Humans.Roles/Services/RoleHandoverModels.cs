using Humans.Roles.Contracts;
using NodaTime;

namespace Humans.Roles.Services;

internal enum HandoverState
{
    NoteMissing = 0,

    /// <summary>The note is written and nobody holds the role yet.</summary>
    Waiting = 1,

    /// <summary>Somebody holds the role: time to talk.</summary>
    Talk = 2,
    Done = 3,
}

/// <summary>The four answers a handover note is made of.</summary>
internal sealed record HandoverNote(string? InProgress, string? WhereThingsAre, string? WhoToTalkTo, string? WishIdKnown)
{
    public IEnumerable<string?> Answers => [InProgress, WhereThingsAre, WhoToTalkTo, WishIdKnown];
}

/// <summary>A handover as the signed-in person may see it.</summary>
/// <param name="Id">Its link key.</param>
/// <param name="Role">The role stepped down from.</param>
/// <param name="UserId">Who steps down.</param>
/// <param name="StopsOn">Their last day.</param>
/// <param name="HasLeft">They no longer hold the role.</param>
/// <param name="State">What it waits for.</param>
/// <param name="Note">What they wrote.</param>
/// <param name="NextPeople">Whoever else holds the role now.</param>
/// <param name="TalkDeclined">They can't talk to the next person.</param>
/// <param name="SuggestedUserId">Null as well when the reader may not see it.</param>
/// <param name="IsMine">The reader is the one stepping down.</param>
/// <param name="IsNext">The reader holds the role now.</param>
/// <param name="CanClose">The reader fills this role, so may end the handover.</param>
internal sealed record HandoverView(
    Guid Id,
    RoleInfo Role,
    Guid UserId,
    LocalDate StopsOn,
    bool HasLeft,
    HandoverState State,
    HandoverNote Note,
    IReadOnlyList<Guid> NextPeople,
    bool TalkDeclined,
    Guid? SuggestedUserId,
    bool IsMine,
    bool IsNext,
    bool CanClose)
{
    /// <summary>What this reader has to do about it now, if anything.</summary>
    public HandoverTask? Task => State switch
    {
        HandoverState.NoteMissing when IsMine => HandoverTask.WriteNote,
        HandoverState.Talk when IsMine && !TalkDeclined => HandoverTask.TalkToNext,
        HandoverState.Talk when IsNext => HandoverTask.TalkToPrevious,
        _ => null,
    };
}

internal enum HandoverTask
{
    WriteNote = 0,
    TalkToNext = 1,
    TalkToPrevious = 2,
}

internal sealed record HandoverResult(Guid? HandoverId = null, string? Refusal = null)
{
    public bool Succeeded => Refusal is null;
}
