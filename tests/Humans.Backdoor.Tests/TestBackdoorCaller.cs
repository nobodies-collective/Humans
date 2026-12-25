using Humans.Auth.Contracts;
using Humans.Backdoor.Services;
using Humans.Base.Constants;
using NSubstitute;

namespace Humans.Backdoor.Tests;

internal static class TestBackdoorCaller
{
    /// <summary>Roles come from <paramref name="roles"/>.</summary>
    public static BackdoorCaller Create(FakeCurrentUserContext caller, ISystemRoleService roles)
    {
        return new BackdoorCaller(caller, roles);
    }

    public static void SignIn(FakeCurrentUserContext caller, ISystemRoleService roles, Guid userId, string[] held)
    {
        caller.AsUser(userId);
        roles.IsUserAdminAsync(userId, Arg.Any<CancellationToken>()).Returns(held.Contains(RoleNames.Admin));
        roles.IsUserBoardMemberAsync(userId, Arg.Any<CancellationToken>()).Returns(held.Contains(RoleNames.Board));
    }
}
