using AwesomeAssertions;
using Humans.Base.Models;
using NodaTime;
using Xunit;

namespace Humans.Base.Tests.Models;

public sealed class OpenWindowTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 5, 5, 12, 0);

    [HumansTheory]
    [InlineData(null, null, true)]
    [InlineData(1, null, false)]
    [InlineData(0, null, true)]
    [InlineData(null, 1, true)]
    [InlineData(null, 0, false)]
    [InlineData(-1, 1, true)]
    [InlineData(-2, -1, false)]
    public void IsOpenAt_NoOverride_FollowsDates(int? opensInHours, int? closesInHours, bool expected) =>
        Window(opensInHours, closesInHours, null).IsOpenAt(Now).Should().Be(expected);

    [HumansTheory]
    [InlineData(1, 2, true)]
    [InlineData(-1, 1, false)]
    public void IsOpenAt_Override_BeatsDates(int opensInHours, int closesInHours, bool forced) =>
        Window(opensInHours, closesInHours, forced).IsOpenAt(Now).Should().Be(forced);

    private static OpenWindow Window(int? opensInHours, int? closesInHours, bool? forced) =>
        new(At(opensInHours), At(closesInHours), forced);

    private static Instant? At(int? hours) => hours is { } h ? Now + Duration.FromHours(h) : null;
}
