using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>Stepping down from a role, and handing it over to whoever comes next.</summary>
internal interface IRoleStepDownService : IApplicationService
{
    /// <summary>
    /// The signed-in person gives up a role they hold, coordinator role included, on <paramref name="stopsOn"/>; today
    /// frees it at once. Opens the step-down and tells whoever can fill the role.
    /// </summary>
    Task<StepDownResult> StepDownAsync(Guid roleId, LocalDate stopsOn, Guid? suggestedUserId, CancellationToken ct = default);

    /// <summary>Changes their mind while they still hold the role; the step-down goes.</summary>
    Task<StepDownResult> KeepRoleAsync(Guid stepDownId, CancellationToken ct = default);

    /// <summary>Every step-down the signed-in person may read: their own, and those of roles they hold or manage.</summary>
    Task<IReadOnlyList<StepDownView>> GetStepDownsAsync(CancellationToken ct = default);

    /// <summary>Saves their own note; <paramref name="finish"/> also calls it done, which takes at least one answer.</summary>
    Task<StepDownResult> SaveNoteAsync(Guid stepDownId, LeavingNote note, bool finish, CancellationToken ct = default);

    /// <summary>
    /// Ends the step-down: the two people talked, the author has nothing to pass on, or whoever fills the role closes it.
    /// </summary>
    Task<StepDownResult> CompleteStepDownAsync(Guid stepDownId, CancellationToken ct = default);

    /// <summary>The author can't talk to the next person, who keeps the note.</summary>
    Task<StepDownResult> DeclineTalkAsync(Guid stepDownId, CancellationToken ct = default);

    /// <summary>Frees the roles whose last day has come and reminds people of unwritten notes.</summary>
    Task RunDailyAsync(CancellationToken ct = default);

    /// <summary>The signed-in person leaves the owner: frees every role they hold there and opens a step-down for each.</summary>
    Task LeaveAsync(Owner owner, CancellationToken ct = default);

    /// <summary>
    /// Somebody was put in the role: a finished note that waited for them is announced to both. Taking a role back ends
    /// one's own step-down.
    /// </summary>
    Task OnAssignedAsync(RoleInfo role, Guid userId, CancellationToken ct = default);
}
