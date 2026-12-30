using AwesomeAssertions;
using Humans.Settings.Contracts;
using Humans.Settings.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NodaTime;
using NSubstitute;

namespace Humans.Settings.Tests;

/// <summary>The /Settings#gate tab.</summary>
public sealed class GateSettingsTabViewComponentTests
{
    [HumansFact]
    public async Task InvokeAsync_ReturnsTheCurrentSettings()
    {
        var settings = Substitute.For<ISettingsService>();
        var opensAt = Instant.FromUtc(2026, 7, 6, 10, 0);
        var active = BurnFixtures.Burn() with { GeneralEntryOpensAt = opensAt };
        var requested = active with { Id = Guid.NewGuid(), GeneralEntryOpensAt = null };
        settings.GetActiveEventSettings().Returns(active);
        settings.GetAllEventSettingsAsync(Arg.Any<CancellationToken>()).Returns([active, requested]);

        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString($"?event={requested.Id}");
        var sut = new GateSettingsTabViewComponent(settings)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext { HttpContext = http },
            },
        };
        var result = await sut.InvokeAsync();
        var model = (GateSettingsTabViewModel)((ViewViewComponentResult)result).ViewData!.Model!;

        model.Selected!.Id.Should().Be(requested.Id);
        model.Selected.GeneralEntryOpensAt.Should().BeNull();
    }
}
