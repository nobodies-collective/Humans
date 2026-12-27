using Humans.Auth.Contracts;
using Humans.Camps.Contracts;
using Humans.CityPlanning.Contracts;
using Humans.Containers.Services;
using Humans.Settings.Contracts;
using NSubstitute;

namespace Humans.Containers.Tests;

internal static class TestContainersCaller
{
    /// <summary>A caller who is Admin unless <paramref name="roles"/> says otherwise.</summary>
    public static ContainersCaller Create(
        FakeCurrentUserContext caller, ISystemRoleService? roles = null, ICampService? camps = null,
        ICityPlanningService? cityPlanning = null, ISettingsService? settings = null)
    {
        if (roles is null)
        {
            roles = Substitute.For<ISystemRoleService>();
            roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        }
        return new ContainersCaller(caller, roles, camps ?? Substitute.For<ICampService>(),
            cityPlanning ?? Substitute.For<ICityPlanningService>(), settings ?? TestEvents.Settings());
    }
}
