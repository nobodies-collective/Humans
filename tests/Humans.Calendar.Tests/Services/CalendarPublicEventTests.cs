using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Enums;
using Humans.Calendar.Data;
using Humans.Calendar.Domain;
using Humans.Calendar.Services;
using Humans.Calendar.Services.Dtos;
using Humans.Teams.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Calendar.Tests.Services;

/// <summary>Only the team's coordinators or the Board make an event public; everyone may still add and edit events.</summary>
public sealed class CalendarPublicEventTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 1, 12, 0);
    private readonly ICalendarRepository _repo = Substitute.For<ICalendarRepository>();
    private readonly ITeamService _teams = Substitute.For<ITeamService>();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _department = Guid.NewGuid();
    private readonly Guid _subTeam = Guid.NewGuid();
    private readonly Guid _otherTeam = Guid.NewGuid();

    public CalendarPublicEventTests()
    {
        var teams = new[] { Team(_department, null), Team(_subTeam, _department), Team(_otherTeam, null) }.ToDictionary(t => t.Id);
        _teams.GetTeamsAsync(Arg.Any<CancellationToken>()).Returns(teams);
        _teams.GetTeamAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call => teams[call.Arg<Guid>()]);
        _teams.GetUserCoordinatedTeamIdsAsync(_userId, Arg.Any<CancellationToken>()).Returns([]);
    }

    private static TeamInfo Team(Guid id, Guid? parent) => new(id, "Team", null, "team", true, false, SystemTeamType.None, false,
        false, false, false, Instant.MinValue, [], parent);

    private CalendarService CreateSut() => new(_repo, _teams, _roles, new FakeClock(Now), Substitute.For<IAuditLogService>(),
        new FakeCurrentUserContext().AsUser(_userId), NullLogger<CalendarService>.Instance);

    private static CreateCalendarEventDto Dto(Guid teamId, bool isPublic) => new("Community call", null, null, null, teamId,
        Now, Now + Duration.FromHours(1), false, null, null, IsPublic: isPublic);

    [HumansFact]
    public async Task GetTeamsCallerCanPublishFor_Coordinator_CoversSubTeams()
    {
        _teams.GetUserCoordinatedTeamIdsAsync(_userId, Arg.Any<CancellationToken>()).Returns([_department]);

        (await CreateSut().GetTeamsCallerCanPublishForAsync()).Should().BeEquivalentTo([_department, _subTeam]);
    }

    [HumansFact]
    public async Task GetTeamsCallerCanPublishFor_Board_CoversEveryTeam()
    {
        _roles.IsUserBoardMemberAsync(_userId, Arg.Any<CancellationToken>()).Returns(true);

        (await CreateSut().GetTeamsCallerCanPublishForAsync()).Should().BeEquivalentTo([_department, _subTeam, _otherTeam]);
    }

    [HumansFact]
    public async Task CreateEvent_PublicByOtherMember_IsNotPublic()
    {
        var result = await CreateSut().CreateEventWithResultAsync(Dto(_otherTeam, isPublic: true));

        result.Succeeded.Should().BeTrue();
        result.Event!.IsPublic.Should().BeFalse();
    }

    [HumansTheory]
    [Xunit.InlineData(false, true)]
    [Xunit.InlineData(true, false)]
    public async Task UpdateEvent_PublicChoice_CountsOnlyFromCoordinator(bool coordinator, bool staysPublic)
    {
        if (coordinator) _teams.GetUserCoordinatedTeamIdsAsync(_userId, Arg.Any<CancellationToken>()).Returns([_otherTeam]);
        var stored = new CalendarEvent { Id = Guid.NewGuid(), Title = "Before", OwningTeamId = _otherTeam, IsPublic = true };
        _repo.UpdateAsync(stored.Id, Arg.Do<Action<CalendarEvent>>(edit => edit(stored)), Arg.Any<CancellationToken>()).Returns(true);

        await CreateSut().UpdateEventWithResultAsync(stored.Id, Dto(_otherTeam, isPublic: false));

        stored.IsPublic.Should().Be(staysPublic);
    }
}
