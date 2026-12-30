using Humans.Base.Authorization;
using Humans.Gdpr.Contracts;
using Humans.Permissions.Contracts;
using Humans.Roles.Contracts;
using Humans.Roles.Domain;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>Roles' whole surface inside the section: the public reads and write plus role management.</summary>
internal interface IRoleManagementService : IRoleService, IRoleWrite, IRoleSeeding
{
    // GDPR and merge: the caching decorator carries IUserDataContributor and IUserMerge and forwards here.
    Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct);

    Task EraseForUserAsync(Guid userId, CancellationToken ct);

    Task ReassignAsync(Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now, CancellationToken ct);

    /// <summary>
    /// Admin, RolesAdmin, holders of the coordinator role on the owner or one of its ancestors, and whoever the owner's
    /// section names in <see cref="IRoleOwner.ListManagedAsync"/>. Coordinators don't touch a coordinator role.
    /// </summary>
    Task<bool> CanManageAsync(Owner owner, Guid userId, CancellationToken ct = default);

    /// <summary>The same authorization used by writes, including coordinator-role restrictions.</summary>
    Task<bool> CanTouchAsync(Owner owner, bool coordinatorRole, CancellationToken ct = default);

    /// <summary>Every owner of every registered kind, with its place in the tree.</summary>
    Task<IReadOnlyList<OwnerView>> GetOwnersAsync(CancellationToken ct = default);

    /// <summary>Active owners where this person may plan roles, including those without roles yet.</summary>
    Task<IReadOnlyList<OwnerView>> GetManagedOwnersAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// The roles this person may see: public roles on active, visible owners, plus private roles and hidden owners'
    /// roles where they hold the role, manage the roles, or are Board. Never an inactive owner's roles.
    /// </summary>
    Task<IReadOnlyList<RoleInfo>> GetVisibleRolesAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Who to talk to about the owner's roles: its coordinators, or the nearest ancestor's, looking past
    /// <paramref name="except"/>.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetContactsAsync(Owner owner, Guid? except = null, CancellationToken ct = default);

    /// <summary>The declared permissions a role on this owner may carry.</summary>
    Task<IReadOnlyList<Permission>> GetPermissionChoicesAsync(Owner owner, CancellationToken ct = default);

    Task<RoleResult> DeleteAsync(Guid roleId, CancellationToken ct = default);

    Task<RoleResult> UnassignAsync(Guid roleId, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// For stepping down: takes the person out of the roles without a permission check, and audits each as
    /// <paramref name="what"/> role.
    /// </summary>
    Task VacateAsync(Guid userId, IReadOnlyCollection<Guid> roleIds, string what, CancellationToken ct = default);

    /// <summary>For <see cref="IRoleTextService"/>, which checked and audits it: stores one role's new description.</summary>
    Task ChangeDescriptionAsync(IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default);
}

/// <summary>An owner with its link key and place in the tree.</summary>
internal sealed record OwnerView(
    Owner Owner, string Key, string Name, string Url, bool IsHidden, bool IsActive, Guid? ParentId)
{
    /// <summary>Whether <c>/Roles</c> and its admin list show it: teams only.</summary>
    public bool IsListed => string.Equals(Owner.Kind, "Team", StringComparison.Ordinal);

    /// <summary>
    /// Whether its roles have a run book and people can step down from them. Camps not yet: theirs may not lose their
    /// last lead.
    /// </summary>
    public bool HasRunBooks => RoleTexts.AreKeptFor(Owner.Kind);

    /// <summary>The page of its role with this link key.</summary>
    public string PathTo(string roleSlug) => $"/Roles/{Owner.Kind}/{Key}/{roleSlug}";

    /// <summary>The MCP tools name an owner by its kind plus its link key or id.</summary>
    public bool Matches(string kind, string keyOrId) =>
        string.Equals(Owner.Kind, kind, StringComparison.OrdinalIgnoreCase)
        && (string.Equals(Key, keyOrId, StringComparison.OrdinalIgnoreCase)
            || (Guid.TryParse(keyOrId, out var id) && Owner.Id == id));
}
