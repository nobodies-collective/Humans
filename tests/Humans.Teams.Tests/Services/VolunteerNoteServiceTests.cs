using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using Humans.Roles.Contracts;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Humans.Teams.Domain;
using Humans.Teams.Services;
using Humans.Teams.Tests.Infrastructure;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Teams.Tests.Services;

public sealed class VolunteerNoteServiceTests : TeamsTestHarness
{
    private readonly FakeCurrentUserContext _caller = new();
    private readonly ITeamService _teams = Substitute.For<ITeamService>();
    private readonly IRoleService _roles = Substitute.For<IRoleService>();
    private readonly List<RoleInfo> _coordinatorRoles = [];
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly TeamRepository _repo;
    private readonly VolunteerNoteService _service;
    private readonly Dictionary<Guid, TeamInfo> _teamsById = [];

    private readonly Guid _volunteer = Guid.NewGuid();
    private readonly Guid _infraCoordinator = Guid.NewGuid();
    private readonly Guid _bothCoordinator = Guid.NewGuid();
    private readonly Guid _infra;
    private readonly Guid _cantina;

    public VolunteerNoteServiceTests()
    {
        _users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new ValueTask<UserInfo?>(UserFixtures.MakeUserInfo(call.ArgAt<Guid>(0))));
        _teams.GetTeamsAsync(Arg.Any<CancellationToken>()).Returns(_teamsById);
        _roles.GetRolesAsync(Arg.Any<CancellationToken>()).Returns(_coordinatorRoles);
        ActivateEvent();
        _infra = AddTeam("Infrastructure", null, [_infraCoordinator, _bothCoordinator], _volunteer);
        _cantina = AddTeam("La Cantina", null, [_bothCoordinator], _volunteer);
        _repo = new TeamRepository(TeamsDbFactory);
        _service = new VolunteerNoteService(_repo, _teams, _roles, _users, _settings, _caller, Clock);
    }

    [HumansFact]
    public async Task GetPanels_CoordinatorOfOneTeam_SeesOnlyThatTeam()
    {
        await AddAsync(_bothCoordinator, _infra, "infra");
        await AddAsync(_bothCoordinator, _cantina, "cantina");

        var panels = await PanelsAsync(_infraCoordinator);

        panels.Should().ContainSingle().Which.TeamId.Should().Be(_infra);
        panels[0].Notes.Should().ContainSingle().Which.Text.Should().Be("infra");
    }

    [HumansFact]
    public async Task GetPanels_CoordinatorOfBothTeams_SeesAPanelEach()
    {
        await AddAsync(_bothCoordinator, _cantina, "cantina");

        var panels = await PanelsAsync(_bothCoordinator);

        panels.Select(p => p.TeamName).Should().Equal("Infrastructure", "La Cantina");
        panels.Select(p => p.Notes.Count).Should().Equal(0, 1);
    }

    [HumansFact]
    public async Task GetPanels_SeveralNotes_NewestFirst()
    {
        await AddAsync(_infraCoordinator, _infra, "older");
        Clock.Advance(Duration.FromHours(1));
        await AddAsync(_bothCoordinator, _infra, " newer\r\nline ");

        var notes = (await PanelsAsync(_infraCoordinator)).Single().Notes;

        notes.Select(n => n.Text).Should().Equal("newer\nline", "older");
        notes.Select(n => n.AuthorId).Should().Equal(_bothCoordinator, _infraCoordinator);
    }

    [HumansTheory]
    [InlineData(nameof(TeamJoinRequestStatus.Pending), 1)]
    [InlineData(nameof(TeamJoinRequestStatus.Rejected), 0)]
    [InlineData(nameof(TeamJoinRequestStatus.Withdrawn), 0)]
    public async Task GetPanels_JoinRequest_ShowsOnlyWhilePending(string status, int panels)
    {
        var applicant = Guid.NewGuid();
        SeedTeam(_infra, "Infrastructure");
        SeedJoinRequest(_infra, applicant, Enum.Parse<TeamJoinRequestStatus>(status));
        await SaveAllAsync();

        _caller.AsUser(_infraCoordinator);
        (await _service.GetPanelsAsync(applicant)).Should().HaveCount(panels);
    }

    [HumansFact]
    public async Task GetPanels_DepartmentCoordinator_SeesSubTeamsNotes()
    {
        var volunteer = Guid.NewGuid();
        var subLead = Guid.NewGuid();
        var subTeam = AddTeam("Power", _infra, [subLead], volunteer);

        _caller.AsUser(_infraCoordinator);
        (await _service.GetPanelsAsync(volunteer)).Select(p => p.TeamId).Should().Equal(subTeam);
        _caller.AsUser(subLead);
        (await _service.GetPanelsAsync(_volunteer)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetPanels_CoordinatorDroppedInRoles_Empty()
    {
        _coordinatorRoles.Clear();

        (await PanelsAsync(_infraCoordinator)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetPanels_OwnProfile_Empty()
    {
        _caller.AsUser(_infraCoordinator);

        (await _service.GetPanelsAsync(_infraCoordinator)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetPanels_AnotherEventActive_LeavesOldNotesOut()
    {
        await AddAsync(_infraCoordinator, _infra, "last event");
        ActivateEvent();

        (await PanelsAsync(_infraCoordinator)).Single().Notes.Should().BeEmpty();

        _settings.GetActiveEventSettings().Returns((EventSettingsInfo?)null);
        (await PanelsAsync(_infraCoordinator)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Add_WithoutAPanel_Denied()
    {
        foreach (var (caller, volunteer) in new[]
                 {
                     (_infraCoordinator, _volunteer), // coordinates another team only
                     (_volunteer, _bothCoordinator), // plain member
                     (_bothCoordinator, Guid.NewGuid()), // not this team's volunteer
                     (_bothCoordinator, _bothCoordinator), // about themselves
                 })
        {
            _caller.AsUser(caller);
            var act = () => _service.AddAsync(_cantina, volunteer, "no");
            await act.Should().ThrowAsync<AccessDeniedException>();
        }

        (await TeamsDb.VolunteerNotes.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task Add_SameNoteTwice_SavesOne()
    {
        await AddAsync(_infraCoordinator, _infra, "note");
        await AddAsync(_infraCoordinator, _infra, "note");

        (await TeamsDb.VolunteerNotes.CountAsync()).Should().Be(1);
    }

    [HumansFact]
    public async Task Add_SameNoteLater_SavesBoth()
    {
        await AddAsync(_infraCoordinator, _infra, "Called, no answer");
        Clock.Advance(Duration.FromDays(1));
        await AddAsync(_infraCoordinator, _infra, "Called, no answer");

        (await TeamsDb.VolunteerNotes.CountAsync()).Should().Be(2);
    }

    [HumansFact]
    public async Task ReassignVolunteerNotes_Merge_FollowTheSurvivor()
    {
        var survivor = Guid.NewGuid();
        await AddAsync(_infraCoordinator, _infra, "note");

        await _repo.ReassignVolunteerNotesAsync(_volunteer, survivor);

        (await _repo.GetVolunteerNotesAsync(_volunteer)).Should().BeEmpty();
        (await _repo.GetVolunteerNotesAsync(survivor)).Should().ContainSingle();
    }

    [HumansFact]
    public async Task RemoveVolunteerNotes_Erasure_LeavesNone()
    {
        await AddAsync(_infraCoordinator, _infra, "note");

        await _repo.RemoveVolunteerNotesAsync(_volunteer);

        (await TeamsDb.VolunteerNotes.CountAsync()).Should().Be(0);
    }

    private void ActivateEvent() =>
        _settings.GetActiveEventSettings().Returns(new EventSettingsInfo(Guid.NewGuid(), "Event", 2026, "Europe/Madrid",
            new LocalDate(2026, 7, 10), -10, 3, 5, new Dictionary<int, int>(), null, null));

    private async Task AddAsync(Guid author, Guid teamId, string text)
    {
        _caller.AsUser(author);
        await _service.AddAsync(teamId, _volunteer, text);
    }

    private Task<IReadOnlyList<VolunteerNotePanel>> PanelsAsync(Guid viewer)
    {
        _caller.AsUser(viewer);
        return _service.GetPanelsAsync(_volunteer);
    }

    private Guid AddTeam(string name, Guid? parentId, Guid[] coordinators, params Guid[] members)
    {
        var id = Guid.NewGuid();
        _teamsById[id] = new TeamInfo(id, name, null, name, true, false, SystemTeamType.None,
            true, false, false, false, Instant.MinValue,
            [.. members.Select(m => new TeamMemberInfo(Guid.NewGuid(), m, "M", null, TeamMemberRole.Member, Instant.MinValue))],
            ParentTeamId: parentId);
        _coordinatorRoles.Add(new RoleInfo(Guid.NewGuid(), TeamOwner.Of(id), "Coordinator", "coordinator", null, null,
            coordinators.Length, [], 0, RolePeriod.YearRound, null, true, true, [],
            [.. coordinators.Select((c, slot) => new RoleHolder(c, slot))]));
        return id;
    }
}
