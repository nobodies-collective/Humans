using AwesomeAssertions;
using System.Globalization;
using Humans.Base.Extensions;
using Humans.Calendar.Contracts;
using Humans.Calendar.Data;
using Humans.Calendar.Services;
using Humans.Calendar.Services.Dtos;
using Humans.Base.Enums;
using Humans.Teams.Contracts;
using Microsoft.Extensions.Logging;
using Xunit;
using NodaTime;
using NSubstitute;
using Humans.Users.Contracts;
using Humans.Base.Configuration;
using Microsoft.Extensions.Options;

namespace Humans.Calendar.Tests.Services;

public class ICalFeedServiceTests
{
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ILogger<ICalFeedService> _logger = Substitute.For<ILogger<ICalFeedService>>();
    private readonly ICalendarFeedTokenService _tokens = Substitute.For<ICalendarFeedTokenService>();

    private readonly ICalendarQueries _calendar = Substitute.For<ICalendarQueries>();
    private readonly ICalendarRepository _repo = Substitute.For<ICalendarRepository>();
    private readonly ITeamService _teams = Substitute.For<ITeamService>();
    private readonly Guid _department = Guid.NewGuid();
    private readonly Guid _subTeam = Guid.NewGuid();
    private readonly Guid _otherTeam = Guid.NewGuid();

    public ICalFeedServiceTests()
    {
        _calendar.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([]);
        _repo.GetFavouriteEventsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _teams.GetUserTeamMembershipsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _teams.GetTeamsAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, TeamInfo>
        {
            [_department] = Team(_department, "Site", null),
            [_subTeam] = Team(_subTeam, "Power", _department),
            [_otherTeam] = Team(_otherTeam, "Kitchen", null),
        });
    }

    private static TeamInfo Team(Guid id, string name, Guid? parent) => new(
        id, name, null, name.ToLowerInvariant(), true, false, SystemTeamType.None, false,
        false, false, false, Instant.MinValue, [], parent);

    private static CalendarEventInfo Event(Guid teamId, string title, Instant start, string? rule = null) => new(
        Guid.NewGuid(), title, null, null, null, teamId, start, start + Duration.FromHours(1), false,
        rule, rule is null ? null : "Europe/Madrid", null, start, start, []);

    private ICalFeedService CreateService(params ICalendarFeedContributor[] contributors) =>
        new(_users, _tokens, contributors, _calendar,
            new CalendarFavouriteService(_repo, _calendar, new FakeCurrentUserContext()), _teams,
            Options.Create(new EmailSettings { BaseUrl = "https://calendar.example" }),
            _logger);

    private static CalendarFeedItem MakeItem(string uid, string source, Instant start) =>
        new(
            Uid: uid,
            Source: source,
            Summary: $"Summary {uid}",
            Description: null,
            Start: start,
            End: start.Plus(Duration.FromHours(2)),
            Location: null,
            Url: "/Shifts/Mine",
            Kinds: CalendarItemKinds.Personal);

    /// <summary>
    /// Stubs the read the way Users answers it: <paramref name="requestedId"/> is the id
    /// the caller asks for, and the row that comes back is <paramref name="resolvedId"/>'s — the
    /// same row for a live account, the survivor's for a merge tombstone.
    /// </summary>
    private void StubUser(Guid requestedId, Guid? icalToken, Guid? resolvedId = null, string language = "en")
    {
        var user = new User
        {
            Id = resolvedId ?? requestedId,
            DisplayName = "Test Human",
            PreferredLanguage = language,
            CreatedAt = Instant.FromUtc(2026, 1, 1, 0, 0),
        };

        // The token is Calendar's own row, keyed by the id asked for — not a field
        // that travels with the merge-resolved user row.
        _tokens.GetAsync(requestedId, Arg.Any<CancellationToken>()).Returns(icalToken);
        var info = UserInfo.Create(
            user: user,
            userEmails: [],
            externalLogins: [],
            profile: null);
        _users.GetUserInfoAsync(requestedId, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>(info));
    }

    [HumansFact]
    public async Task GetFeedItemsAsync_MergesContributors()
    {
        var early = Instant.FromUtc(2026, 7, 1, 10, 0);
        var late = Instant.FromUtc(2026, 7, 3, 10, 0);
        var service = CreateService(
            new FakeContributor(MakeItem("b@x", "Shifts", late)),
            new FakeContributor(MakeItem("a@x", "Events", early)));

        var items = await service.GetFeedItemsAsync(Guid.NewGuid());

        items.Should().HaveCount(2);
        items.Select(i => i.Uid).Should().BeEquivalentTo(["a@x", "b@x"]);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetFeedItemsAsync_ContributorFails_LogsThenPropagates(bool dependencyCancelled)
    {
        Exception exception = dependencyCancelled
            ? new OperationCanceledException()
            : new InvalidOperationException("boom");
        var service = CreateService(new FakeContributor(exception));
        var act = () => service.GetFeedItemsAsync(Guid.NewGuid());

        if (dependencyCancelled)
            (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(exception);
        else
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
        var errors = _logger.ReceivedCalls().Where(call => call.GetArguments()[0] is LogLevel.Error).ToList();
        errors.Should().ContainSingle();
        errors.Single().GetArguments()[3].Should().BeSameAs(exception);
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_UnknownUser_ReturnsNull()
    {
        _users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>((UserInfo?)null));
        var service = CreateService();

        var ics = await service.GetFeedIcsAsync(Guid.NewGuid(), Guid.NewGuid());

        ics.Should().BeNull();
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_NoTokenOnUser_ReturnsNull()
    {
        var userId = Guid.NewGuid();
        StubUser(userId, icalToken: null);
        var service = CreateService();

        var ics = await service.GetFeedIcsAsync(userId, Guid.NewGuid());

        ics.Should().BeNull();
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_WrongToken_ReturnsNull()
    {
        var userId = Guid.NewGuid();
        StubUser(userId, icalToken: Guid.NewGuid());
        var service = CreateService();

        var ics = await service.GetFeedIcsAsync(userId, Guid.NewGuid());

        ics.Should().BeNull();
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_MergedUserToken_ReturnsNull()
    {
        var tombstoneId = Guid.NewGuid();
        var survivorId = Guid.NewGuid();
        var survivorToken = Guid.NewGuid();
        // Same resolution, but now the token presented is the survivor's own, so the token
        // check alone would pass. The feed is still a 404: serving it would answer the old
        // URL under an id that no longer names a human, and tell whoever holds that URL
        // which account absorbed it.
        StubUser(tombstoneId, icalToken: survivorToken, resolvedId: survivorId);
        var service = CreateService();

        var ics = await service.GetFeedIcsAsync(tombstoneId, survivorToken);

        ics.Should().BeNull();
    }

    [HumansTheory]
    [MemberData(nameof(SupportedCultures.All), MemberType = typeof(SupportedCultures))]
    public async Task GetFeedIcsAsync_ValidToken_WritesUtcEvents(string language)
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        using var callerCulture = new CultureScope("en");
        StubUser(userId, icalToken: token, language: language);
        var contributor = Substitute.For<ICalendarFeedContributor>();
        contributor.GetCalendarItemsForUserAsync(userId, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            await Task.Yield();
            return [
                MakeItem("later@humans.nobodies.team", "Events", Instant.FromUtc(2026, 7, 3, 8, 0)),
                MakeItem("shift-1@humans.nobodies.team", "Shifts", Instant.FromUtc(2026, 7, 2, 8, 0))
                    with { Summary = $"Owner language {CultureInfo.CurrentUICulture.Name}", },
            ];
        });
        var service = CreateService(contributor);

        var ics = await service.GetFeedIcsAsync(userId, token);

        ics.Should().NotBeNull();
        ics.Should().Contain("BEGIN:VCALENDAR");
        ics.Should().Contain($"SUMMARY:Owner language {language}");
        CultureInfo.CurrentCulture.Name.Should().Be("en");
        CultureInfo.CurrentUICulture.Name.Should().Be("en");
        ics.Should().Contain("UID:shift-1@humans.nobodies.team");
        ics.Should().Contain("DTSTART:20260702T080000Z");
        ics.Should().Contain("DTEND:20260702T100000Z");
        ics.Should().Contain("CATEGORIES:Shifts");
        ics.Should().Contain("URL:https://calendar.example/Shifts/Mine");
        ics.Should().Contain("X-WR-CALNAME:Nobodies");

        // Round-trips through the same library calendar clients use.
        var parsed = Ical.Net.Calendar.Load(ics);
        parsed!.Events.Select(e => e.Uid).Should().Equal("shift-1@humans.nobodies.team", "later@humans.nobodies.team");
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_RepeatingItem_IsOneSeries()
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        StubUser(userId, icalToken: token);
        var start = Instant.FromUtc(2026, 6, 2, 17, 0);
        var item = MakeItem("wg@humans.nobodies.team", "Workgroups", start) with { RecurrenceRule = "FREQ=WEEKLY;COUNT=3", RecurrenceTimezone = "Europe/Madrid" };
        var service = CreateService(new FakeContributor(item));

        var ics = await service.GetFeedIcsAsync(userId, token);

        ics.Should().Contain("DTSTART;TZID=Europe/Madrid:20260602T190000");
        ics.Should().Contain("RRULE:FREQ=WEEKLY;COUNT=3");
        Ical.Net.Calendar.Load(ics)!.Events.Should().ContainSingle();
    }

    [HumansTheory]
    [InlineData("20260731T235959", "20260731T215959Z")]
    [InlineData("20261130T235959", "20261130T225959Z")]
    [InlineData(" 20261130t235959 ", "20261130T225959Z")]
    [InlineData("20261130T235959Z", "20261130T235959Z")]
    [InlineData("20261130", "20261129T230000Z")]
    [InlineData(" 20261130 ", "20261129T230000Z")]
    [InlineData("20260329T023000", "20260329T013000Z")]
    [InlineData("20261025T023000", "20261025T003000Z")]
    public async Task GetFeedIcsAsync_FiniteZonedSeries_EmitsUtcUntil(string cutoff, string expected)
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        StubUser(userId, token);
        var rule = $"FREQ=DAILY;UNTIL={cutoff}";
        var item = MakeItem("finite@humans.nobodies.team", "Workgroups", Instant.FromUtc(2026, 3, 1, 17, 0))
            with
        { RecurrenceRule = rule, RecurrenceTimezone = "Europe/Madrid", };

        var ics = await CreateService(new FakeContributor(item)).GetFeedIcsAsync(userId, token);

        ics.Should().Contain($"RRULE:FREQ=DAILY;UNTIL={expected}");
        ics.Should().Contain("DTSTART;TZID=Europe/Madrid:20260301T180000");
        item.RecurrenceRule.Should().Be(rule);
    }

    [HumansFact]
    public void TimedDateCutoff_RetainsItsExistingMidnightBoundary()
    {
        var start = new Ical.Net.DataTypes.CalDateTime(new DateTime(2026, 11, 28, 18, 0, 0), "Europe/Madrid", hasTime: true);
        var original = new Ical.Net.CalendarComponents.CalendarEvent
        {
            DtStart = start,
            DtEnd = start.AddHours(1),
            RecurrenceRule = CalendarRecurrenceRules.ParseRecurrenceRule("FREQ=DAILY;UNTIL=20261130"),
        };

        original.GetOccurrences(start, new Ical.Net.Evaluation.EvaluationOptions()).Take(4)
            .Select(o => o.Period.StartTime.Value).Should().Equal(
                new DateTime(2026, 11, 28, 18, 0, 0), new DateTime(2026, 11, 29, 18, 0, 0));
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_LocationUrl_LeadsDescription()
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        StubUser(userId, icalToken: token);
        const string url = "https://meet.example.org/abc";
        var start = Instant.FromUtc(2026, 6, 2, 17, 0);
        var service = CreateService(new FakeContributor(
            MakeItem("a@x", "Workgroups", start) with { Description = "Agenda", Location = "Room 1", LocationUrl = url },
            MakeItem("b@x", "Workgroups", start.Plus(Duration.FromHours(2))) with { Description = null, Location = null, LocationUrl = url }));

        var ics = await service.GetFeedIcsAsync(userId, token);

        ics.Should().Contain($"X-GOOGLE-CONFERENCE:{url}");
        var events = Ical.Net.Calendar.Load(ics)!.Events;
        events[0]!.Description.Should().Be($"{url}\n\nAgenda");
        events[0]!.Location.Should().Be("Room 1");
        events[1]!.Description.Should().Be(url);
        events[1]!.Location.Should().Be(url);
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_NoItems_StillValidCalendar()
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        StubUser(userId, icalToken: token);
        var service = CreateService(new FakeContributor());

        var ics = await service.GetFeedIcsAsync(userId, token);

        ics.Should().NotBeNull();
        var parsed = Ical.Net.Calendar.Load(ics);
        parsed!.Events.Should().BeEmpty();
    }

    private static readonly Instant June5 = Instant.FromUtc(2026, 6, 5, 9, 0);

    private static Task<IReadOnlyList<CalendarOccurrence>> JuneAsync(ICalFeedService service, Guid userId, bool skipFailures = false) =>
        service.GetOccurrencesAsync(userId, Instant.FromUtc(2026, 6, 1, 0, 0), Instant.FromUtc(2026, 7, 1, 0, 0),
            DateTimeZoneProviders.Tzdb["Europe/Madrid"], skipFailures);

    [HumansFact]
    public async Task GetOccurrencesAsync_MemberOfSubTeam_SeesPublicOwnFavourites()
    {
        var userId = Guid.NewGuid();
        var favourite = Event(_otherTeam, "Favourite", June5);
        _calendar.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns(
        [
            Event(_otherTeam, "Community call", June5) with { IsPublic = true },
            Event(_subTeam, "Own team", June5),
            Event(_department, "Department", June5),
            favourite,
            Event(_otherTeam, "Someone else's", June5),
        ]);
        _teams.GetUserTeamMembershipsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([new UserTeamMembershipInfo(_subTeam, "Power", TeamMemberRole.Member)]);
        _repo.GetFavouriteEventsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([new Humans.Calendar.Domain.CalendarEvent { Id = favourite.Id, Title = favourite.Title }]);

        var occurrences = await JuneAsync(CreateService(), userId);

        occurrences.ToDictionary(o => o.Title, o => o.Kinds, StringComparer.Ordinal).Should().BeEquivalentTo(
            new Dictionary<string, CalendarItemKinds>(StringComparer.Ordinal)
            {
                ["Community call"] = CalendarItemKinds.Public,
                ["Own team"] = CalendarItemKinds.Teams,
                ["Department"] = CalendarItemKinds.Teams,
                ["Favourite"] = CalendarItemKinds.Personal,
            });
    }

    [HumansFact]
    public async Task GetOccurrencesAsync_RepeatingContributedItem_IsExpanded()
    {
        var item = MakeItem("wg@x", "Workgroups", Instant.FromUtc(2026, 5, 4, 17, 0))
            with
        { RecurrenceRule = "FREQ=WEEKLY;UNTIL=20260610T235959", RecurrenceTimezone = "Europe/Madrid", };

        var occurrences = await JuneAsync(CreateService(new FakeContributor(item)), Guid.NewGuid());

        occurrences.Select(o => o.OccurrenceStartUtc).Should().Equal(
            Instant.FromUtc(2026, 6, 1, 17, 0), Instant.FromUtc(2026, 6, 8, 17, 0));
        occurrences.Should().OnlyContain(o => o.IsContributed() && o.Kinds == CalendarItemKinds.Personal);
    }

    [HumansFact]
    public async Task GetOccurrencesAsync_SkippingFailures_KeepsTheRest()
    {
        _calendar.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([Event(_otherTeam, "Community call", June5) with { IsPublic = true }]);
        var unreadable = MakeItem("b@x", "Workgroups", June5) with
        {
            RecurrenceRule = "FREQ=WEEKLY;INTERVAL=oops",
            RecurrenceTimezone = "Europe/Madrid",
        };
        var service = CreateService(new FakeContributor(new InvalidOperationException("boom")),
            new FakeContributor(MakeItem("c@x", "Workgroups", June5), unreadable),
            new FakeContributor(MakeItem("a@x", "Shifts", June5)));

        var occurrences = await JuneAsync(service, Guid.NewGuid(), skipFailures: true);

        occurrences.Select(o => o.Title).Should().Equal("Community call", "Summary a@x");
        _logger.ReceivedCalls().Where(call => call.GetArguments()[0] is LogLevel.Error).Should().HaveCount(2);
    }

    [HumansFact]
    public async Task GetFeedIcsAsync_ChangedSeries_SendsEachChange()
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        StubUser(userId, token);
        var start = Instant.FromUtc(2026, 6, 2, 17, 0);
        var second = start + Duration.FromDays(7);
        var moved = start + Duration.FromDays(15);
        var series = Event(_otherTeam, "Community call", start, "FREQ=WEEKLY;COUNT=4") with
        {
            IsPublic = true,
            Exceptions =
            [
                new(Guid.NewGuid(), second, true, null, null, null, null, null, null),
                new(Guid.NewGuid(), start + Duration.FromDays(14), false, moved, moved + Duration.FromHours(1), "Moved call", null, null, null),
            ],
        };
        _calendar.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([series]);

        var ics = await CreateService().GetFeedIcsAsync(userId, token);

        ics.Should().Contain("SUMMARY:Kitchen: Community call");
        ics.Should().Contain("EXDATE;TZID=Europe/Madrid:20260609T190000");
        ics.Should().Contain("RECURRENCE-ID;TZID=Europe/Madrid:20260616T190000");
        // What a calendar app ends up showing.
        Ical.Net.Calendar.Load(ics)!.GetOccurrences<Ical.Net.CalendarComponents.CalendarEvent>()
            .Select(o => o.Period.StartTime.AsUtc).Order().Should().Equal(
                start.ToDateTimeUtc(), moved.ToDateTimeUtc(), (start + Duration.FromDays(21)).ToDateTimeUtc());
    }

    private sealed class FakeContributor : ICalendarFeedContributor
    {
        private readonly CalendarFeedItem[] _items;
        private readonly Exception? _throw;

        public FakeContributor(params CalendarFeedItem[] items) => _items = items;

        public FakeContributor(Exception throwOnCall)
        {
            _items = [];
            _throw = throwOnCall;
        }

        public Task<IReadOnlyList<CalendarFeedItem>> GetCalendarItemsForUserAsync(Guid userId, CancellationToken ct)
        {
            if (_throw is not null) throw _throw;
            return Task.FromResult<IReadOnlyList<CalendarFeedItem>>(_items);
        }
    }
}
