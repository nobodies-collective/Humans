using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Camps.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using NSubstitute;
using Xunit;

namespace Humans.Camps.Tests.ViewComponents;

/// <summary>
/// Covers <see cref="CampsSearchResultViewComponent"/>: the global-search row for a camp.
/// Callers pass a camp id and nothing else, so resolving the
/// active event's season name is the behaviour.
/// </summary>
public class CampsSearchResultViewComponentTests
{
    private readonly ICampManagement _camps = Substitute.For<ICampManagement>();

    [HumansFact]
    public async Task InvokeAsync_ActiveEvent_ShowsSeasonName()
    {
        StubSettings(publicYear: 2026);
        var id = StubCamp("garden", (2025, "Old Name"), (2026, "Garden of Joy"));

        var result = await CreateComponent().InvokeAsync(id);

        var model = result.Should().BeOfType<ViewViewComponentResult>()
            .Subject.ViewData!.Model.Should().BeOfType<CampsSearchResultViewModel>().Subject;
        model.Name.Should().Be("Garden of Joy");
        model.Slug.Should().Be("garden");
    }

    [HumansTheory]
    [InlineData(CampSeasonStatus.Pending, CampSeasonStatus.Pending)]
    [InlineData(CampSeasonStatus.Active, null)]
    [InlineData(CampSeasonStatus.Full, null)]
    public async Task InvokeAsync_HiddenSeason_CarriesItsStatus(CampSeasonStatus status, CampSeasonStatus? shown)
    {
        StubSettings(publicYear: 2026);
        var camp = Camp("garden", (2026, "Garden"));
        camp = camp with { Seasons = [camp.Seasons[0] with { Status = status }] };
        _camps.GetCampWithoutRolesAsync(camp.Id, Arg.Any<CancellationToken>()).Returns(camp);

        var result = await CreateComponent().InvokeAsync(camp.Id);

        result.Should().BeOfType<ViewViewComponentResult>()
            .Subject.ViewData!.Model.Should().BeOfType<CampsSearchResultViewModel>()
            .Subject.HiddenStatus.Should().Be(shown);
    }

    [HumansFact]
    public async Task InvokeAsync_NoSeasonForEvent_ShowsSlug()
    {
        StubSettings(publicYear: 2026);
        var id = StubCamp("garden", (2024, "Long Ago"));

        var result = await CreateComponent().InvokeAsync(id);

        result.Should().BeOfType<ViewViewComponentResult>()
            .Subject.ViewData!.Model.Should().BeOfType<CampsSearchResultViewModel>()
            .Subject.Name.Should().Be("garden");
    }

    [HumansFact]
    public async Task InvokeAsync_UnknownId_RendersNothing()
    {
        _camps.GetCampWithoutRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((CampInfo?)null);

        (await CreateComponent().InvokeAsync(Guid.NewGuid()))
            .Should().BeOfType<ContentViewComponentResult>().Which.Content.Should().BeEmpty();
        await _camps.DidNotReceive().GetSettingsAsync(Arg.Any<CancellationToken>());
    }

    private CampsSearchResultViewComponent CreateComponent() => new(_camps)
    {
        ViewComponentContext = new ViewComponentContext
        {
            ViewContext = new ViewContext { HttpContext = new DefaultHttpContext() },
        },
    };

    private void StubSettings(int publicYear) =>
        _camps.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { ActiveEventSettingsId = EventIdFor(publicYear) });

    /// <summary>One stand-in Settings event per year.</summary>
    private static Guid EventIdFor(int year) => new(year, 0, 0, new byte[8]);

    private Guid StubCamp(string slug, params (int Year, string Name)[] seasons)
    {
        var camp = Camp(slug, seasons);
        _camps.GetCampWithoutRolesAsync(camp.Id, Arg.Any<CancellationToken>()).Returns(camp);
        return camp.Id;
    }

    private static CampInfo Camp(string slug, params (int Year, string Name)[] seasons)
    {
        var campId = Guid.NewGuid();
        return new CampInfo(
            campId, slug, "camp@example.org", string.Empty,
            IsSwissCamp: false, TimesAtNowhere: 0,
            Seasons: [.. seasons.Select(s => new CampSeasonInfo(
                Guid.NewGuid(), campId, null, s.Name,
                BlurbShort: string.Empty, Languages: string.Empty, Vibes: [],
                Status: CampSeasonStatus.Active,
                AcceptingMembers: YesNoMaybe.Yes, KidsWelcome: YesNoMaybe.Yes,
                AdultPlayspace: AdultPlayspacePolicy.No, MemberCount: 0,
                SoundZone: null, SpaceRequirement: null, ElectricalGrid: null,
                EeSlotCount: 0, EeGrantedCount: null, JoinedMemberCount: null)
            {
                EventSettingsId = EventIdFor(s.Year),
            })]);
    }
}
