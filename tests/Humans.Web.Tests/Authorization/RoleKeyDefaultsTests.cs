using AwesomeAssertions;
using Humans.Auth.Data;
using Humans.Base.Constants;
using Humans.Base.Interfaces;
using Humans.Permissions.Contracts;
using Humans.Web.Extensions;

namespace Humans.Web.Tests.Authorization;

/// <summary>
/// The role key copy writes a list frozen in Auth, because it has to outlive <c>Permission.AdminRoles</c>. A shipped
/// handover is never edited, so every code default changed since it shipped is listed here: deleting
/// <c>AdminRoles</c> has to carry these into data first, or their holders lose access.
/// </summary>
public sealed class RoleKeyDefaultsTests
{
    private static readonly string[] HeldInCode = [RoleNames.Admin, RoleNames.Board];

    /// <summary>Pairs the handover writes whose key was renamed after it shipped (nobodies-collective/Humans#1444).</summary>
    private static readonly (string Role, string PermissionKey)[] RenamedSince = [("TeamsAdmin", "Teams.Manage")];

    /// <summary>Code defaults added or renamed after the handover shipped (nobodies-collective/Humans#1444).</summary>
    private static readonly (string Role, string PermissionKey)[] AddedSince =
        [("CampsAdmin", "Camp.Manage"), ("TeamsAdmin", "Team.Manage")];

    [HumansFact]
    public void Defaults_AgainstTheCodeList_DifferByChangesSince()
    {
        var inCode = Declared()
            .SelectMany(permission => permission.AdminRoles
                .Where(role => !HeldInCode.Contains(role, StringComparer.Ordinal))
                .Select(role => (role, permission.Key)));

        RoleKeyDefaultsHandover.Defaults.Except(RenamedSince).Concat(AddedSince).Should().BeEquivalentTo(inCode);
    }

    [HumansFact]
    public void Defaults_Each_IsDeclared()
    {
        var roles = SectionDiscoveryExtensions.DiscoverImplementations<ISectionRoles>()
            .SelectMany(section => section.Roles).Select(role => role.Name).ToList();
        var keys = Declared().Select(permission => permission.Key).ToList();

        RoleKeyDefaultsHandover.Defaults.Except(RenamedSince)
            .Should().OnlyContain(d => roles.Contains(d.Role) && keys.Contains(d.PermissionKey));
        RoleKeyDefaultsHandover.Defaults.Should().NotContain(d => HeldInCode.Contains(d.Role));
    }

    private static List<Permission> Declared() =>
        [.. SectionDiscoveryExtensions.DiscoverImplementations<ISectionPermissions>().SelectMany(s => s.Permissions)];
}
