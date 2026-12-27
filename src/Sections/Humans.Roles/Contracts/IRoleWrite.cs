using Humans.Base.Authorization;
using Humans.Base.Interfaces;

namespace Humans.Roles.Contracts;

/// <summary>The Roles writes other sections call.</summary>
public interface IRoleWrite : IApplicationService
{
    /// <summary>
    /// Takes the person out of every role on the owner, audited as <paramref name="actorUserId"/>. Owner sections call
    /// it before ending a membership. Does nothing when they hold none.
    /// </summary>
    Task RemoveAsync(Owner owner, Guid userId, Guid actorUserId, CancellationToken ct = default);

    /// <summary>
    /// Seats the person in the owner's coordinator role, audited as <paramref name="actorUserId"/>, for a section that
    /// runs the role on its own pages (Camps' leads). Makes the role, private and named <paramref name="roleName"/>,
    /// when the owner has none, and adds a place when all are taken. The section has checked that the actor may, and
    /// that the person belongs to the owner. The audit entries say <paramref name="ownerName"/>, since an owner made
    /// this moment has no name to look up yet. False when they already hold it.
    /// </summary>
    Task<bool> AddCoordinatorAsync(
        Owner owner, string ownerName, string roleName, Guid userId, Guid actorUserId, CancellationToken ct = default);

    /// <summary>Deletes every role on an owner that is going away, audited as <paramref name="actorUserId"/>.</summary>
    Task DeleteAllAsync(Owner owner, Guid actorUserId, CancellationToken ct = default);
}
