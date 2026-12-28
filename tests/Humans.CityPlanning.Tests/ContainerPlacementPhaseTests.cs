using AwesomeAssertions;
using Humans.CityPlanning.Contracts;
using Humans.Audit.Contracts;
using Humans.Camps.Contracts;
using Humans.Teams.Contracts;
using Humans.CityPlanning.Services;

using Humans.CityPlanning.Data;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NSubstitute;
using Humans.Users.Contracts;

namespace Humans.CityPlanning.Tests;

public sealed class ContainerPlacementPhaseTests : CityPlanningTestBase
{
    private readonly CityPlanningService _sut;

    public ContainerPlacementPhaseTests()
        : base(Instant.FromUtc(2026, 4, 26, 10, 0))
    {
        var campService = Substitute.For<ICampService>();
        campService.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo());
        var repo = new CityPlanningRepository(CityPlanningDbFactory);
        var options = new CityPlanningOptions { CityPlanningTeamSlug = "city-planning" };
        _sut = new CityPlanningService(
            repo, Clock, campService, Substitute.For<IUserService>(), Substitute.For<IAuditLogService>(), ActiveEvent(), NewCaller(Substitute.For<ITeamService>(), Options.Create(options)));
    }

    [HumansFact]
    public async Task ContainerPlacement_Open_SetsOpenTimestamp()
    {
        var userId = Guid.NewGuid();

        await AsAdmin(_sut).OpenContainerPlacementAsync();

        var settings = (await _sut.GetSettingsAsync())!;
        settings.IsContainerPlacementOpen.Should().BeTrue();
        var stored = await CityPlanningDb.CityPlanningSettings.AsNoTracking().SingleAsync();
        stored.ContainerPlacementOpenedAt.Should().Be(Clock.GetCurrentInstant());
        stored.ContainerPlacementClosedAt.Should().BeNull();
    }

    [HumansFact]
    public async Task ContainerPlacement_Close_SetsClosedTimestamp()
    {
        var userId = Guid.NewGuid();
        await AsAdmin(_sut).OpenContainerPlacementAsync();

        await AsAdmin(_sut).CloseContainerPlacementAsync();

        var settings = (await _sut.GetSettingsAsync())!;
        settings.IsContainerPlacementOpen.Should().BeFalse();
        var stored = await CityPlanningDb.CityPlanningSettings.AsNoTracking().SingleAsync();
        stored.ContainerPlacementClosedAt.Should().Be(Clock.GetCurrentInstant());
    }
}
