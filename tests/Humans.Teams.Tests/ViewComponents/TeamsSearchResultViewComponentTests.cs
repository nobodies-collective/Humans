using AwesomeAssertions;
using Humans.Teams.Contracts;
using Humans.Teams.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using NodaTime;
using NSubstitute;

namespace Humans.Teams.Tests.ViewComponents;

/// <summary>
/// Callers pass a team id and nothing else, so the fetch and the empty-content fallback are the
/// whole behaviour.
/// </summary>
public class TeamsSearchResultViewComponentTests
{
    private readonly ITeamService _teams = Substitute.For<ITeamService>();

    [HumansFact]
    public async Task Invoke_KnownId_ShowsTeam()
    {
        var id = Guid.NewGuid();
        _teams.GetTeamAsync(id, Arg.Any<CancellationToken>())
            .Returns(Team(id, "Kitchen", "kitchen"));

        var result = await CreateComponent().InvokeAsync(id);

        var model = result.Should().BeOfType<ViewViewComponentResult>()
            .Subject.ViewData!.Model.Should().BeOfType<TeamsSearchResultViewModel>().Subject;
        model.Name.Should().Be("Kitchen");
        model.Slug.Should().Be("kitchen");
    }

    [HumansFact]
    public async Task Invoke_UnknownId_RendersNothing()
    {
        _teams.GetTeamAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((TeamInfo?)null);

        (await CreateComponent().InvokeAsync(Guid.NewGuid()))
            .Should().BeOfType<ContentViewComponentResult>().Which.Content.Should().BeEmpty();
    }

    private TeamsSearchResultViewComponent CreateComponent() => new(_teams)
    {
        ViewComponentContext = new ViewComponentContext
        {
            ViewContext = new ViewContext { HttpContext = new DefaultHttpContext() },
        },
    };

    private static TeamInfo Team(Guid id, string name, string slug) => new(
        id, name, null, slug,
        IsActive: true, IsSystemTeam: false, SystemTeamType: Base.Enums.SystemTeamType.None,
        RequiresApproval: false, IsPublicPage: true, IsHidden: false, IsPromotedToDirectory: false,
        CreatedAt: Instant.FromUtc(2026, 1, 1, 0, 0), Members: []);
}
