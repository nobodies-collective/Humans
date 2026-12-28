using AwesomeAssertions;
using Humans.Containers.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Containers.Tests;

public class ContainersArchitectureTests
{
    [HumansFact]
    public void AuditSubjectTypes_AreLiterals_NotNameof()
    {
        // These are literal string values we store in the DB. Pinned so a rename can't
        // quietly change them and orphan existing audit_log rows
        // (memory/code/type-name-as-persisted-string.md).
        ContainersAuditSubjectTypes.Container.Should().Be("Container");
        ContainersAuditSubjectTypes.ContainerPlacement.Should().Be("ContainerPlacement");
        ContainersAuditSubjectTypes.Camp.Should().Be("Camp");
        ContainersAuditSubjectTypes.Team.Should().Be("Team");
    }

    [HumansFact]
    public void Section_RegistersItsOwnAuthorizationHandler()
    {
        // The handler's own tests build it by hand, so they pass even when this registration is missing.
        Registrations().Should().ContainSingle(d =>
            d.ServiceType == typeof(IAuthorizationHandler)
            && d.ImplementationType!.Name == "ContainerAuthorizationHandler");
    }

    private static ServiceCollection Registrations()
    {
        var services = new ServiceCollection();
        new Section().Register(services, new ConfigurationBuilder().Build());
        return services;
    }
}
