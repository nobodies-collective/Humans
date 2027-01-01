using AwesomeAssertions;
using Humans.Base;
using Humans.Base.Enums;
using Humans.Google.Contracts;
using Humans.Roles.Contracts;
using Humans.Teams.Contracts;
using Humans.Teams.Controllers;
using Humans.Teams.Models;
using Humans.Teams.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;

namespace Humans.Teams.Tests.Controllers;

public sealed class TeamControllerLeaveTests
{
    private readonly TeamInfo _team = new(Guid.NewGuid(), "Power", null, "power", true, false,
        SystemTeamType.None, false, false, false, false, Instant.FromUtc(2026, 1, 1, 0, 0), []);
    private readonly ITeamPageService _pages = Substitute.For<ITeamPageService>();
    private readonly TeamController _controller;

    public TeamControllerLeaveTests()
    {
        var teams = Substitute.For<ITeamManagementService>();
        teams.GetTeamBySlugAsync("power", Arg.Any<CancellationToken>()).Returns(_team);
        _controller = new TeamController(teams, _pages, Substitute.For<IUserService>(), Substitute.For<ITeamResourceService>(),
            Substitute.For<IStringLocalizer<TeamsResource>>(), Substitute.For<IStringLocalizer<SharedResource>>(),
            Substitute.For<IAuthorizationService>(), NullLogger<TeamController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    [HumansFact]
    public async Task Leave_WithRoles_ListsOnlyThisTeamsRoles()
    {
        var here = Role(_team.Id);
        _pages.GetMyRolesAsync(Arg.Any<CancellationToken>()).Returns([here, Role(Guid.NewGuid())]);

        var view = (await _controller.Leave("power", CancellationToken.None)).Should().BeOfType<ViewResult>().Which;

        view.Model.Should().BeOfType<LeaveTeamViewModel>().Which.Roles.Should().Equal(here);
    }

    [HumansFact]
    public async Task Leave_WithoutRoles_GoesBackToTheTeam()
    {
        _pages.GetMyRolesAsync(Arg.Any<CancellationToken>()).Returns([Role(Guid.NewGuid())]);

        (await _controller.Leave("power", CancellationToken.None)).Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    private static RoleInfo Role(Guid teamId) =>
        new(Guid.NewGuid(), TeamOwner.Of(teamId), "Lead", "lead", null, null, 1, [Roles.Contracts.SlotPriority.None], 0,
            RolePeriod.Event, null, true, false, [], []);
}
