using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Teams.Contracts;
using Humans.Teams.Services;
using NodaTime;

namespace Humans.Teams.Tests.Services;

public sealed class TeamSlugResolverTests
{
    private static readonly TeamInfo Team = new(Guid.NewGuid(), "Sound Camp", null, "sound-camp", true, false,
        SystemTeamType.None, false, false, false, false, Instant.FromUtc(2026, 1, 1, 0, 0), [],
        CustomSlug: "sound");

    private static readonly IReadOnlyDictionary<Guid, TeamInfo> TeamsById = new Dictionary<Guid, TeamInfo>
    {
        [Team.Id] = Team,
    };

    [HumansTheory]
    [Xunit.InlineData("sound-camp")]
    [Xunit.InlineData("Sound-Camp")]
    [Xunit.InlineData("sound")]
    [Xunit.InlineData("SOUND")]
    public void Find_SlugOrCustomSlug_IgnoresCase(string slug) =>
        TeamSlugResolver.Find(TeamsById, slug).Should().BeSameAs(Team);

    [HumansFact]
    public void Find_UnknownSlug_ReturnsNull() =>
        TeamSlugResolver.Find(TeamsById, "lights").Should().BeNull();
}
