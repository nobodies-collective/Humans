using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>Stepping down from a team role, and the emails when people leave or get one.</summary>
internal interface IRoleStepDownService : IApplicationService
{
    /// <summary>
    /// The signed-in person gives up a role they hold, coordinator role included, after <paramref name="lastDay"/>; today
    /// frees it at once. Saves the run book with it and tells whoever can fill the role, <paramref name="suggestedUserId"/>
    /// included, who is not stored. Returns the refusal, or null when done.
    /// </summary>
    Task<string?> StepDownAsync(Guid roleId, LocalDate lastDay, Guid? suggestedUserId, string? runBook, CancellationToken ct = default);

    /// <summary>Changes their mind while they still hold the role. Returns the refusal, or null when done.</summary>
    Task<string?> KeepRoleAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Frees the places whose last day has passed.</summary>
    Task RunDailyAsync(CancellationToken ct = default);

    /// <summary>The signed-in person leaves the owner: frees every role they hold there and tells who can fill each.</summary>
    Task LeaveAsync(Owner owner, CancellationToken ct = default);

    /// <summary>Tells the person who was just put in a team role, and nobody else in it.</summary>
    Task OnAssignedAsync(RoleInfo role, Guid userId, CancellationToken ct = default);
}
