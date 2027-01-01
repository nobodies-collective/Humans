using Humans.Base.Interfaces.Repositories;
using Humans.Roles.Domain;
using NodaTime;

namespace Humans.Roles.Data;

internal interface IRoleRepository : IRepository
{
    /// <summary>Every role with its assignments, untracked.</summary>
    Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken ct = default);

    /// <summary>One save: inserts the role with its <paramref name="versions"/>.</summary>
    Task AddAsync(Role role, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default);

    /// <summary>Saves the role's own fields and inserts <paramref name="versions"/>; assignments are untouched.</summary>
    Task UpdateAsync(Role role, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default);

    /// <summary>
    /// One save: inserts the role when <paramref name="isNew"/>, otherwise saves its own fields, then inserts
    /// <paramref name="added"/>. False when a slot or a person is already taken, or the id is.
    /// </summary>
    Task<bool> SaveWithAssignmentsAsync(Role role, bool isNew, IReadOnlyList<RoleAssignment> added, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>False when the slot or the person is already taken on that role.</summary>
    Task<bool> AddAssignmentAsync(RoleAssignment assignment, CancellationToken ct = default);

    /// <summary>Takes the person out of <paramref name="roleIds"/>. Returns the roles they left.</summary>
    Task<IReadOnlyList<Guid>> RemoveAssignmentsAsync(Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken ct = default);

    /// <summary>
    /// One save: sets the holder's last day, null to stay, and saves the texts as <see cref="SaveTextAsync"/> does. False
    /// when they don't hold the role.
    /// </summary>
    Task<bool> SetLastDayAsync(
        Guid roleId, Guid userId, LocalDate? lastDay, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default);

    /// <summary>One save: inserts one role's <paramref name="versions"/>, oldest first, and puts the last one on the role.</summary>
    Task SaveTextAsync(IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default);

    /// <summary>Every saved text of one role, untracked.</summary>
    Task<IReadOnlyList<RoleTextVersion>> GetTextVersionsAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Every text the person saved, untracked.</summary>
    Task<IReadOnlyList<RoleTextVersion>> GetTextVersionsByAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Deletes the person's assignments, and takes their name off the texts they saved: those are the role's.</summary>
    Task EraseUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Moves every assignment and saved text to the survivor. Where the survivor already holds the role, the assignment
    /// is dropped with its last day. Returns how many assignments moved.
    /// </summary>
    Task<int> ReassignUserAsync(Guid fromUserId, Guid toUserId, CancellationToken ct = default);
}
