using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using Humans.Base.Interfaces;
using Humans.Camps.Contracts;
using Humans.CityPlanning.Contracts;
using Humans.Containers.Contracts;
using Humans.Containers.Data;
using Humans.Containers.Domain;
using Humans.Containers.Services;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Containers.Tests.Services;

/// <summary>What a camp lead is refused: the caller here leads <see cref="LedCampId"/> and holds no role.</summary>
public sealed class ServiceAccessTests
{
    private const string GeoJson = """{"type":"Feature","geometry":{"type":"Polygon","coordinates":[[[0,0],[0,1],[1,1],[0,0]]]},"properties":{"center_lng":0,"center_lat":0,"rotation_degrees":0}}""";
    private static readonly Guid LedCampId = Guid.NewGuid();
    private static readonly Guid OtherCampId = Guid.NewGuid();
    private static readonly Guid LeadUserId = Guid.NewGuid();

    private readonly ICampService _camps = Substitute.For<ICampService>();
    private readonly ICityPlanningService _cityPlanning = Substitute.For<ICityPlanningService>();
    private readonly ISettingsService _settings = TestEvents.Settings();
    private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();
    private readonly DbContextOptions<ContainersDbContext> _options = TestDbOptions.InMemory<ContainersDbContext>();
    private readonly Service _sut;

    public ServiceAccessTests()
    {
        foreach (var evt in new[] { TestEvents.Event, TestEvents.NextEvent })
            _camps.GetCampsForEventAsync(evt.Id, Arg.Any<CancellationToken>())
                .Returns([Camp(LedCampId, evt, lead: true), Camp(OtherCampId, evt, lead: false)]);
        _sut = new Service(new Repository(new TestDbContextFactory<ContainersDbContext>(_options)),
            Substitute.For<IFileStorage>(), _camps, Substitute.For<ITeamService>(), _settings, _auditLog,
            new FakeClock(Instant.FromUtc(2026, 5, 8, 10, 0)),
            TestContainersCaller.Create(new FakeCurrentUserContext().AsUser(LeadUserId),
                Substitute.For<ISystemRoleService>(), _camps, _cityPlanning, _settings),
            NullLogger<Service>.Instance);
    }

    [HumansFact]
    public async Task ManageWrites_AnotherCampsContainer_AreDenied()
    {
        var container = await SeedAsync(OtherCampId, null);

        await AssertDeniedAsync(
            () => _sut.CreateAsync(new ContainerData(OtherCampId, "New", null)),
            () => _sut.UpdateAsync(container, new ContainerData(OtherCampId, "Renamed", null)),
            () => _sut.DeleteAsync(container));
    }

    [HumansFact]
    public async Task UpdateAsync_SubmittedCampId_IsIgnored()
    {
        var theirs = await SeedAsync(OtherCampId, null);
        var mine = await SeedAsync(LedCampId, null);

        await AssertDeniedAsync(() => _sut.UpdateAsync(theirs, new ContainerData(LedCampId, "Taken", null)));

        var saved = await _sut.UpdateAsync(mine, new ContainerData(OtherCampId, "Kitchen", null));
        saved.Value!.CampId.Should().Be(LedCampId);
    }

    [HumansFact]
    public async Task ManageWrites_DepartmentContainer_AreDenied()
    {
        var container = await SeedAsync(null, Guid.NewGuid());

        await AssertDeniedAsync(
            () => _sut.UpdateAsync(container, new ContainerData(LedCampId, "Renamed", null)),
            () => _sut.DeleteAsync(container));
    }

    [HumansFact]
    public async Task ManageWrites_NoActiveEvent_AreDenied()
    {
        var container = await SeedAsync(LedCampId, null);
        _settings.GetActiveEventSettings().Returns((EventSettingsInfo?)null);

        await AssertDeniedAsync(
            () => _sut.CreateAsync(new ContainerData(LedCampId, "New", null)),
            () => _sut.UpdateAsync(container, new ContainerData(LedCampId, "Renamed", null)),
            () => _sut.DeleteAsync(container));
    }

    [HumansFact]
    public async Task PlacementWrites_NamedEventClosed_AreDenied()
    {
        var container = await SeedAsync(LedCampId, null);
        _cityPlanning.IsContainerPlacementOpenAsync(TestEvents.Event.Id, Arg.Any<CancellationToken>()).Returns(true);

        await AssertDeniedAsync(
            () => _sut.SavePlacementAsync(container, TestEvents.NextEvent.Id, GeoJson),
            () => _sut.ClearPlacementAsync(container, TestEvents.NextEvent.Id),
            () => _sut.UpdatePlacementNotesAsync(container, TestEvents.NextEvent.Id, "notes", null, false));

        (await _sut.SavePlacementAsync(container, TestEvents.Event.Id, GeoJson)).ErrorKey.Should().BeNull();
    }

    [HumansFact]
    public async Task GetOwnersAsync_CampLead_IsDenied() => await AssertDeniedAsync(() => _sut.GetOwnersAsync(null));

    private async Task AssertDeniedAsync(params Func<Task>[] calls)
    {
        var before = await _sut.GetAllAsync();
        foreach (var call in calls)
            await call.Should().ThrowAsync<AccessDeniedException>();
        (await _sut.GetAllAsync()).Should().BeEquivalentTo(before);
        _auditLog.ReceivedCalls().Should().BeEmpty();
    }

    private async Task<Guid> SeedAsync(Guid? campId, Guid? departmentId)
    {
        var container = new Container { Id = Guid.NewGuid(), CampId = campId, DepartmentId = departmentId, Name = "Container" };
        await using var ctx = new ContainersDbContext(_options);
        ctx.Containers.Add(container);
        await ctx.SaveChangesAsync();
        return container.Id;
    }

    private static CampInfo Camp(Guid campId, EventSettingsInfo evt, bool lead) =>
        new(campId, $"camp-{campId}", string.Empty, string.Empty, false, 0,
        [
            new CampSeasonInfo(Guid.NewGuid(), campId, null, "Camp", string.Empty, string.Empty,
                [], CampSeasonStatus.Active, YesNoMaybe.No, YesNoMaybe.No, AdultPlayspacePolicy.No,
                0, null, null, null, 0, null, null)
            { EventSettingsId = evt.Id },
        ])
        { LeadUserIds = lead ? [LeadUserId] : [] };
}
