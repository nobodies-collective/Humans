using Humans.Base.Interfaces.Repositories;
using Humans.Roles.Domain;
using NodaTime;

namespace Humans.Roles.Data;

internal interface IRoleRepository : IRepository
{
    /// <summary>Every role with its assignments, untracked.</summary>
    Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken ct = default);

    Task AddAsync(Role role, CancellationToken ct = default);

    /// <summary>Saves the role's own fields; assignments are untouched.</summary>
    Task UpdateAsync(Role role, CancellationToken ct = default);

    /// <summary>
    /// One save: inserts the role when <paramref name="isNew"/>, otherwise saves its own fields, then inserts
    /// <paramref name="added"/>. False when a slot or a person is already taken, or the id is.
    /// </summary>
    Task<bool> SaveWithAssignmentsAsync(Role role, bool isNew, IReadOnlyList<RoleAssignment> added, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>False when the slot or the person is already taken on that role.</summary>
    Task<bool> AddAssignmentAsync(RoleAssignment assignment, CancellationToken ct = default);

    /// <summary>
    /// One save: takes the person out of <paramref name="roleIds"/>, marks their step-downs there freed at
    /// <paramref name="now"/> and inserts <paramref name="opened"/>. Returns the roles they left.
    /// </summary>
    Task<IReadOnlyList<Guid>> RemoveAssignmentsAsync(
        Guid userId, IReadOnlyCollection<Guid> roleIds, Instant now, IReadOnlyList<RoleStepDown> opened, CancellationToken ct = default);

    /// <summary>Deletes the person's assignments and step-downs, and clears them where they were suggested.</summary>
    Task EraseUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Moves every assignment, step-down and suggestion to the survivor. Where the survivor already holds the role, the
    /// assignment is dropped, and so is a step-down still to come: it would end the survivor's own. Returns how many
    /// assignments moved.
    /// </summary>
    Task<int> ReassignUserAsync(Guid fromUserId, Guid toUserId, CancellationToken ct = default);

    /// <summary>Every step-down, untracked.</summary>
    Task<IReadOnlyList<RoleStepDown>> GetStepDownsAsync(CancellationToken ct = default);

    Task AddStepDownAsync(RoleStepDown stepDown, CancellationToken ct = default);

    Task UpdateStepDownAsync(RoleStepDown stepDown, CancellationToken ct = default);

    Task DeleteStepDownAsync(Guid stepDownId, CancellationToken ct = default);
}
