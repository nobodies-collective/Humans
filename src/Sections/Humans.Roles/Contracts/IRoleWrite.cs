using Humans.Base.Authorization;
using Humans.Base.Interfaces;

namespace Humans.Roles.Contracts;

/// <summary>
/// The Roles writes other sections call. Each but <see cref="RemoveAsync"/> acts as the signed-in person, under the
/// same checks as the role pages.
/// </summary>
public interface IRoleWrite : IApplicationService
{
    /// <summary>
    /// Takes the person out of every role on the owner, audited as <paramref name="actorUserId"/>. Owner sections call
    /// it before ending a membership. Does nothing when they hold none.
    /// </summary>
    Task RemoveAsync(Owner owner, Guid userId, Guid actorUserId, CancellationToken ct = default);

    Task<RoleResult> CreateAsync(Owner owner, RoleInput input, CancellationToken ct = default);

    Task<RoleResult> DeleteAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Puts the person in the lowest open slot, after the owner's section has made them a member.</summary>
    Task<RoleResult> AssignAsync(Guid roleId, Guid userId, CancellationToken ct = default);
}

/// <summary>
/// What a role form sends. <paramref name="GoogleGroup"/> is the role's email group, as the full address or its local
/// part, blank for none: only Admin and RolesAdmin change it, and an address something else already uses saves with a
/// warning.
/// </summary>
public sealed record RoleInput(
    string Name,
    string? CustomSlug,
    string? Description,
    int SlotCount,
    IReadOnlyList<SlotPriority> Priorities,
    int SortOrder,
    RolePeriod Period,
    int? EstimatedHours,
    bool IsPublic,
    bool IsCoordinator,
    IReadOnlyList<string> PermissionKeys,
    string? GoogleGroup = null);

/// <summary><paramref name="Warning"/> is set on a saved change the caller should still hear about.</summary>
public sealed record RoleResult(RoleInfo? Role = null, string? Refusal = null, string? Warning = null)
{
    public bool Succeeded => Refusal is null;
}
