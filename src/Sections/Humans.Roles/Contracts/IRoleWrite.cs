using Humans.Base.Authorization;
using Humans.Base.Interfaces;

namespace Humans.Roles.Contracts;

/// <summary>The Roles writes other sections call.</summary>
public interface IRoleWrite : IApplicationService
{
    /// <summary>
    /// Takes the person out of every role on the owner. Owner sections call it, having checked the caller,
    /// before ending a membership. Does nothing when they hold none.
    /// </summary>
    Task RemoveAsync(Owner owner, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// The signed-in person leaves the owner: takes them out of every role there and opens a handover for each, which
    /// <see cref="RemoveAsync"/> does not. Does nothing when they hold none.
    /// </summary>
    Task LeaveAsync(Owner owner, CancellationToken ct = default);
}
