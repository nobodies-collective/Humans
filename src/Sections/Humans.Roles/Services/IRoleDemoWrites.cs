using Humans.Base.Attributes;
using Humans.Base.Authorization;
using Humans.Base.Interfaces;

namespace Humans.Roles.Services;

/// <summary>
/// The writes the demo story makes for the admin who started it, whose right to manage the role is still checked. Takes
/// the actor: only code inside Roles that has already decided who acts may call it.
/// </summary>
[InternalContract]
internal interface IRoleDemoWrites : IApplicationService
{
    /// <summary>As <see cref="IRoleManagementService.CreateAsync"/>, for <paramref name="actorUserId"/>.</summary>
    Task<RoleResult> CreateAsync(Owner owner, RoleInput input, Guid actorUserId, CancellationToken ct = default);

    /// <summary>As <see cref="IRoleManagementService.AssignAsync"/>, for <paramref name="actorUserId"/>.</summary>
    Task<RoleResult> AssignAsync(Guid roleId, Guid userId, Guid actorUserId, CancellationToken ct = default);

    /// <summary>As <see cref="IRoleManagementService.DeleteAsync"/>, for <paramref name="actorUserId"/>.</summary>
    Task<RoleResult> DeleteAsync(Guid roleId, Guid actorUserId, CancellationToken ct = default);
}
