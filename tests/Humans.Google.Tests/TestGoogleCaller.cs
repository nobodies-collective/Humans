using Humans.Auth.Contracts;
using Humans.Google.Services;
using Humans.Permissions.Contracts;
using Humans.Teams.Contracts;
using NSubstitute;

namespace Humans.Google.Tests;

internal static class TestGoogleCaller
{
    /// <summary>Every signed-in caller holds Admin unless <paramref name="roles"/> says otherwise.</summary>
    public static GoogleCaller Create(
        FakeCurrentUserContext caller,
        ISystemRoleService? roles = null,
        IPermissionService? permissions = null,
        ITeamService? teams = null,
        bool allowCoordinators = false)
    {
        if (roles is null)
        {
            roles = Substitute.For<ISystemRoleService>();
            roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        }
        return new GoogleCaller(caller, roles, permissions ?? Substitute.For<IPermissionService>(),
            teams ?? Substitute.For<ITeamService>(),
            new TeamResourceManagementOptions { AllowCoordinatorsToManageResources = allowCoordinators });
    }
}
