using Humans.Base.Configuration;
using Humans.Calendar.Contracts;
using Humans.Calendar.Data;
using Humans.Calendar.Services;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Humans.Calendar.Tests;

/// <summary>The real "what is on a person's calendar" service over substituted reads, for a member with no favourites.</summary>
internal static class CalendarFeeds
{
    internal static ICalFeedService Create(
        ICalendarQueries calendar, ITeamService teams, params ICalendarFeedContributor[] contributors) =>
        Create(calendar, teams, Substitute.For<IUserService>(), Substitute.For<ICalendarFeedTokenService>(), contributors);

    internal static ICalFeedService Create(
        ICalendarQueries calendar, ITeamService teams, IUserService users, ICalendarFeedTokenService tokens,
        params ICalendarFeedContributor[] contributors)
    {
        var repo = Substitute.For<ICalendarRepository>();
        repo.GetFavouriteEventsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        teams.GetUserTeamMembershipsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        return new ICalFeedService(users, tokens, contributors, calendar,
            new CalendarFavouriteService(repo, calendar, new FakeCurrentUserContext()), teams,
            Options.Create(new EmailSettings { BaseUrl = "https://calendar.example" }), NullLogger<ICalFeedService>.Instance);
    }
}
