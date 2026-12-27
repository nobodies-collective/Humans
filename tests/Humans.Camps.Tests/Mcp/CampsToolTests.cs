using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Camps.Mcp;
using NSubstitute;

namespace Humans.Camps.Tests.Mcp;

public sealed class CampsToolTests
{
    private static readonly Guid EventId = Guid.NewGuid();
    private readonly ICampService _camps = Substitute.For<ICampService>();

    [HumansFact]
    public async Task List_DraftSeason_LeavesCampOut()
    {
        _camps.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new CampSettingsInfo
        {
            ActiveEventSettingsId = EventId,
            Events = [new(EventId, "Nowhere 2026", 2026, true)],
        });
        _camps.GetCampsForEventAsync(EventId, Arg.Any<CancellationToken>())
            .Returns([Camp("open", CampSeasonStatus.Active), Camp("draft", CampSeasonStatus.Pending)]);

        var result = await new CampsTool(_camps).ListAsync();

        result.Select(c => c.Slug).Should().Equal("open");
    }

    private static CampInfo Camp(string slug, CampSeasonStatus status)
    {
        var id = Guid.NewGuid();
        var season = new CampSeasonInfo(Guid.NewGuid(), id, null, slug, "short", "en", [CampVibe.ChillOut], status,
            YesNoMaybe.Yes, YesNoMaybe.No, AdultPlayspacePolicy.No, 0, null, null, null, 0, 0, 0)
        { EventSettingsId = EventId };
        return new CampInfo(id, slug, $"{slug}@example.com", "+34600000000", false, 1, [season]);
    }
}
