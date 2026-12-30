using Humans.Roles.Contracts;
using NodaTime;

namespace Humans.Roles.Services;

internal enum StepDownState
{
    NoteMissing = 0,

    /// <summary>The note is written and nobody holds the role yet.</summary>
    Waiting = 1,

    /// <summary>Somebody holds the role: time to talk.</summary>
    Talk = 2,
    Done = 3,
}

/// <summary>The four answers a leaving note is made of.</summary>
internal sealed record LeavingNote(string? InProgress, string? WhereThingsAre, string? WhoToTalkTo, string? WishIdKnown)
{
    public IEnumerable<string?> Answers => [InProgress, WhereThingsAre, WhoToTalkTo, WishIdKnown];
}

/// <summary>A step-down as the signed-in person may see it.</summary>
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
/// <param name="CanClose">The reader fills this role, so may end the step-down.</param>
internal sealed record StepDownView(
    Guid Id,
    RoleInfo Role,
    Guid UserId,
    LocalDate StopsOn,
    bool HasLeft,
    StepDownState State,
    LeavingNote Note,
    IReadOnlyList<Guid> NextPeople,
    bool TalkDeclined,
    Guid? SuggestedUserId,
    bool IsMine,
    bool IsNext,
    bool CanClose)
{
    /// <summary>What this reader has to do about it now, if anything.</summary>
    public StepDownTask? Task => State switch
    {
        StepDownState.NoteMissing when IsMine => StepDownTask.WriteNote,
        StepDownState.Talk when IsMine && !TalkDeclined => StepDownTask.TalkToNext,
        StepDownState.Talk when IsNext => StepDownTask.TalkToPrevious,
        _ => null,
    };
}

internal enum StepDownTask
{
    WriteNote = 0,
    TalkToNext = 1,
    TalkToPrevious = 2,
}

internal sealed record StepDownResult(Guid? StepDownId = null, string? Refusal = null)
{
    public bool Succeeded => Refusal is null;
}
