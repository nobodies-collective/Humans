using Humans.Auth.Contracts;
using Humans.Finance.Services;
using NSubstitute;

namespace Humans.Finance.Tests;

internal static class TestFinanceCaller
{
    /// <summary>Every signed-in caller holds Admin unless <paramref name="roles"/> says otherwise.</summary>
    public static FinanceCaller Create(FakeCurrentUserContext caller, ISystemRoleService? roles = null)
    {
        if (roles is null)
        {
            roles = Substitute.For<ISystemRoleService>();
            roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        }
        return new FinanceCaller(caller, roles);
    }
}
