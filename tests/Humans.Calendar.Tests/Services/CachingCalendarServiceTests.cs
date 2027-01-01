using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Calendar.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NodaTime.Testing;
using Humans.Calendar.Services.Dtos;
using Humans.Calendar.Services;
using Humans.Calendar.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Calendar.Tests.Services;

public sealed class CachingCalendarServiceTests
{
    private static readonly FakeCurrentUserContext CalendarCaller = new FakeCurrentUserContext().AsUser(Guid.NewGuid());

    [HumansFact]
    public Task UpdateEventWithResult_SaveAcknowledgementFails_ReloadsCalendar() =>
        CheckCommittedSaveAsync(async (sut, ev, _) =>
        {
            var dto = new CreateCalendarEventDto("After", null, null, null, ev.OwningTeamId,
                ev.StartUtc, ev.EndUtc, false, ev.RecurrenceRule, ev.RecurrenceTimezone);
            (await sut.UpdateEventWithResultAsync(ev.Id, dto))
                .Succeeded.Should().BeFalse();
        });

    [HumansFact]
    public Task CancelOccurrence_SaveAcknowledgementFails_ReloadsCalendar() =>
        CheckCommittedSaveAsync(async (sut, ev, failure) =>
        {
            Func<Task> mutate = () => sut.CancelOccurrenceAsync(ev.Id, ev.StartUtc);
            (await mutate.Should().ThrowAsync<DbUpdateException>()).Which.Should().BeSameAs(failure);
        });

    private static async Task CheckCommittedSaveAsync(
        Func<CachingCalendarService, CalendarEvent, DbUpdateException, Task> mutate)
    {
        var acknowledgement = new FailedSaveAcknowledgement();
        var options = new DbContextOptionsBuilder<CalendarDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(acknowledgement).Options;
        var repo = new CalendarRepository(new TestDbContextFactory<CalendarDbContext>(options));
        var before = BuildInfo(title: "Before");
        var ev = new CalendarEvent
        {
            Id = before.Id,
            Title = before.Title,
            OwningTeamId = before.OwningTeamId,
            StartUtc = before.StartUtc,
            EndUtc = before.EndUtc,
            CreatedAt = before.CreatedAt,
            UpdatedAt = before.UpdatedAt,
            CreatedByUserId = Guid.NewGuid(),
            RecurrenceRule = "FREQ=DAILY;COUNT=3",
            RecurrenceTimezone = "UTC",
        };
        await repo.AddAsync(ev);
        var inner = new CalendarService(repo, CalendarServiceValidationTests.ActiveTeams(), Substitute.For<ISystemRoleService>(),
            new FakeClock(before.UpdatedAt), Substitute.For<IAuditLogService>(), CalendarCaller, NullLogger<CalendarService>.Instance);
        var services = new ServiceCollection();
        services.AddKeyedScoped<ICalendarService>(CachingCalendarService.InnerServiceKey, (_, _) => inner);
        await using var provider = services.BuildServiceProvider();
        var sut = new CachingCalendarService(provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CachingCalendarService>.Instance);
        await WarmAsync(sut);
        acknowledgement.Fail = true;
        await mutate(sut, ev, acknowledgement.Failure);

        var stored = await inner.GetAllEventInfosAsync();
        (await sut.GetAllEventInfosAsync()).Should().BeEquivalentTo(stored,
            "a save can commit before its acknowledgement fails");
    }

    private sealed class FailedSaveAcknowledgement : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public DbUpdateException Failure { get; } = new("Save acknowledgement lost");
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,
            int result, CancellationToken cancellationToken = default) =>
            Fail ? throw Failure : ValueTask.FromResult(result);
    }

    public CachingCalendarServiceTests()
    {
        _inner.CancelOccurrenceAsync(Arg.Any<Guid>(), Arg.Any<Instant?>(),
            Arg.Any<CancellationToken>(), Arg.Any<LocalDate?>()).Returns(true);
        _inner.OverrideOccurrenceAsync(Arg.Any<Guid>(), Arg.Any<Instant?>(), Arg.Any<OverrideOccurrenceDto>(), Arg.Any<CancellationToken>(), Arg.Any<LocalDate?>()).Returns(true);
    }

    private readonly ICalendarService _inner = Substitute.For<ICalendarService>();
    private readonly ILogger<CachingCalendarService> _logger = Substitute.For<ILogger<CachingCalendarService>>();

    private CachingCalendarService CreateSut()
    {
        var services = new ServiceCollection();
        services.AddKeyedScoped<ICalendarService>(
            CachingCalendarService.InnerServiceKey, (_, _) => _inner);
        return new CachingCalendarService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), _logger);
    }

    private static Task WarmAsync(CachingCalendarService sut) =>
        ((IHostedService)sut).StartAsync(CancellationToken.None);

    [HumansFact]
    public async Task DateOccurrenceCancellation_Forwarded_RefreshesDates()
    {
        var day = new LocalDate(2026, 3, 29);
        var before = BuildInfo() with
        {
            IsAllDay = true,
            StartUtc = null,
            EndUtc = null,
            StartDate = day,
            EndDateExclusive = day.PlusDays(1),
            RecurrenceRule = "FREQ=DAILY;COUNT=1",
            RecurrenceTimezone = null,
        };
        var after = before with
        {
            Exceptions = [new CalendarEventExceptionInfo(Guid.NewGuid(), null, true, null, null,
                null, null, null, null, day)],
        };
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([before]);
        _inner.GetEventInfoAsync(before.Id, Arg.Any<CancellationToken>()).Returns(after);
        var sut = CreateSut();
        await WarmAsync(sut);
        var detail = await sut.GetEventInfoAsync(before.Id);
        detail!.StartDate.Should().Be(day);
        detail.EndDateExclusive.Should().Be(day.PlusDays(1));
        detail.StartUtc.Should().BeNull();
        await sut.CancelOccurrenceAsync(before.Id, null, originalDate: day);
        await _inner.Received(1).CancelOccurrenceAsync(before.Id, null, Arg.Any<CancellationToken>(), day);
        var occurrences = await sut.GetTeamOccurrencesAsync(before.OwningTeamId, Instant.FromUtc(2026, 3, 28, 0, 0),
            Instant.FromUtc(2026, 3, 30, 0, 0), DateTimeZoneProviders.Tzdb["Europe/Madrid"]);
        occurrences.Should().BeEmpty();
    }

    [HumansFact]
    public async Task WarmAllAsync_LoadsCalendarEventInfosFromInnerReadSurface()
    {
        var info = BuildInfo(title: "Cached");
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([info]);

        var sut = CreateSut();

        await WarmAsync(sut);

        sut.Entries.Should().Be(1);
        sut.ContainsKey(info.Id).Should().BeTrue();
    }

    [HumansFact]
    public async Task GetEventInfoAsync_AfterWarmup_AnswersFromCache()
    {
        var info = BuildInfo(title: "Cached event");
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([info]);

        var sut = CreateSut();
        await WarmAsync(sut);

        var detail = await sut.GetEventInfoAsync(info.Id);

        detail.Should().NotBeNull();
        detail.Id.Should().Be(info.Id);
        detail.Title.Should().Be("Cached event");
    }

    [HumansFact]
    public async Task GetTeamOccurrencesAsync_AnswersFromCachedReadModel()
    {
        var teamId = Guid.NewGuid();
        var inWindow = BuildInfo(
            teamId: teamId,
            title: "In window",
            start: Instant.FromUtc(2026, 6, 5, 10, 0),
            end: Instant.FromUtc(2026, 6, 5, 11, 0));
        var outsideWindow = BuildInfo(
            teamId: teamId,
            title: "Outside window",
            start: Instant.FromUtc(2027, 1, 1, 0, 0),
            end: Instant.FromUtc(2027, 1, 1, 1, 0));
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([inWindow, outsideWindow]);

        var sut = CreateSut();

        var results = await sut.GetTeamOccurrencesAsync(
            teamId, Instant.FromUtc(2026, 6, 1, 0, 0),
            Instant.FromUtc(2026, 6, 30, 0, 0), DateTimeZoneProviders.Tzdb["Europe/Madrid"]);

        results.Should().ContainSingle();
        results[0].EventId.Should().Be(inWindow.Id);
    }

    [HumansFact]
    public async Task GetTeamOccurrencesAsync_AllDayBoundsFollowViewerMidnight()
    {
        var day = new LocalDate(2026, 6, 5);
        var first = BuildInfo(title: "Today", start: null, end: null) with
        {
            IsAllDay = true,
            StartUtc = null,
            EndUtc = null,
            StartDate = day,
            EndDateExclusive = day.PlusDays(1),
        };
        var next = first with { Id = Guid.NewGuid(), Title = "Tomorrow", StartDate = day.PlusDays(1), EndDateExclusive = day.PlusDays(2) };
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([first, next]);
        var sut = CreateSut();
        var zone = DateTimeZoneProviders.Tzdb["America/Los_Angeles"];

        var results = await sut.GetTeamOccurrencesAsync(first.OwningTeamId, day.AtMidnight().InZoneLeniently(zone).ToInstant(),
            day.PlusDays(1).AtMidnight().InZoneLeniently(zone).ToInstant(), zone);

        results.Should().ContainSingle().Which.EventId.Should().Be(first.Id);
    }

    [HumansFact]
    public async Task GetTeamOccurrencesAsync_LateViewerDate_KeepsLastOccurrence()
    {
        var day = new LocalDate(2026, 6, 5);
        var last = BuildInfo(title: "Last day", start: null, end: null) with
        {
            IsAllDay = true,
            StartUtc = null,
            EndUtc = null,
            StartDate = day,
            EndDateExclusive = day.PlusDays(1),
            RecurrenceRule = "FREQ=DAILY;COUNT=1",
            RecurrenceUntilDate = day,
        };
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([last]);
        var sut = CreateSut();
        var zone = DateTimeZoneProviders.Tzdb["Pacific/Honolulu"];
        var from = day.At(new LocalTime(23, 0)).InZoneLeniently(zone).ToInstant();

        var results = await sut.GetTeamOccurrencesAsync(last.OwningTeamId, from, from.Plus(Duration.FromHours(1)), zone);

        results.Should().ContainSingle().Which.EventId.Should().Be(last.Id);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateEventWithResultAsync_Delegated_RefreshesEntry(bool abortAfterCommit)
    {
        using var cancellation = new CancellationTokenSource();
        var created = new CalendarEvent
        {
            Id = Guid.NewGuid(),
            Title = "Created",
            OwningTeamId = Guid.NewGuid(),
            StartUtc = Instant.FromUtc(2026, 7, 1, 9, 0),
            EndUtc = Instant.FromUtc(2026, 7, 1, 10, 0),
            CreatedByUserId = Guid.NewGuid(),
            CreatedAt = Instant.FromUtc(2026, 7, 1, 8, 0),
            UpdatedAt = Instant.FromUtc(2026, 7, 1, 8, 0),
        };
        var dto = new CreateCalendarEventDto(
            created.Title, null, null, null, created.OwningTeamId,
            created.StartUtc, created.EndUtc, false, null, null);
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([]);
        _inner.CreateEventWithResultAsync(dto, Arg.Any<CancellationToken>())
            .Returns(CalendarEventMutationResult.Success(created));
        _inner.GetEventInfoAsync(created.Id, Arg.Any<CancellationToken>())
            .Returns(call => { call.Arg<CancellationToken>().ThrowIfCancellationRequested(); return CalendarOccurrenceExpander.ToInfo(created); });

        var sut = CreateSut();
        await WarmAsync(sut);

        _inner.When(inner => inner.CreateEventWithResultAsync(dto, cancellation.Token))
            .Do(_ => { if (abortAfterCommit) cancellation.Cancel(); });
        await sut.CreateEventWithResultAsync(dto, cancellation.Token);
        sut.IsWarmedUp.Should().BeTrue();

        sut.ContainsKey(created.Id).Should().BeTrue();
        await _inner.Received(1).CreateEventWithResultAsync(dto, cancellation.Token);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateEventWithResultAsync_RefreshesCommittedEntry(bool abortAfterCommit)
    {
        using var cancellation = new CancellationTokenSource();
        var before = BuildInfo(title: "Before edit");
        var after = before with { Title = "After edit" };
        var updated = new CalendarEvent { Id = before.Id, Title = after.Title };
        var dto = new CreateCalendarEventDto(after.Title, null, null, null, before.OwningTeamId,
            before.StartUtc, before.EndUtc, false, null, null);
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([before]);
        _inner.GetEventInfoAsync(before.Id, Arg.Any<CancellationToken>())
            .Returns(call => { call.Arg<CancellationToken>().ThrowIfCancellationRequested(); return after; });
        _inner.UpdateEventWithResultAsync(before.Id, dto, cancellation.Token)
            .Returns(_ =>
            {
                if (abortAfterCommit) cancellation.Cancel();
                return CalendarEventMutationResult.Success(updated);
            });
        var sut = CreateSut();
        await WarmAsync(sut);

        var result = await sut.UpdateEventWithResultAsync(before.Id, dto, cancellation.Token);

        result.Succeeded.Should().BeTrue();
        sut.IsWarmedUp.Should().BeTrue();
        (await sut.GetEventInfoAsync(before.Id))!.Title.Should().Be(after.Title);
        await _inner.Received(1).UpdateEventWithResultAsync(before.Id, dto, cancellation.Token);
    }

    // Invariant: a per-occurrence write has no cache row of its own, so it must evict and
    // reload the PARENT event. Without the ReplaceAsync(eventId) in the decorator, every
    // read serves the pre-cancel series until the process restarts.
    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelOccurrenceAsync_RefreshesTheParentEventEntry(bool abortAfterCommit)
    {
        using var cancellation = new CancellationTokenSource();
        var before = BuildInfo(title: "Weekly standup");
        var after = before with { Title = "Weekly standup (one cancelled)" };
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([before]);
        _inner.GetEventInfoAsync(before.Id, Arg.Any<CancellationToken>()).Returns(call => { call.Arg<CancellationToken>().ThrowIfCancellationRequested(); return after; });

        var sut = CreateSut();
        await WarmAsync(sut);

        var occurrence = Instant.FromUtc(2026, 6, 8, 10, 0);
        _inner.When(inner => inner.CancelOccurrenceAsync(before.Id, occurrence, cancellation.Token))
            .Do(_ => { if (abortAfterCommit) cancellation.Cancel(); });
        await sut.CancelOccurrenceAsync(before.Id, occurrence, cancellation.Token);
        sut.IsWarmedUp.Should().BeTrue();

        await _inner.Received(1).CancelOccurrenceAsync(
            before.Id, occurrence, cancellation.Token);
        var reloaded = await sut.GetEventInfoAsync(before.Id);
        reloaded!.Title.Should().Be(after.Title, because: "the parent entry is reloaded after a per-occurrence write");
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OverrideOccurrenceAsync_RefreshesTheParentEventEntry(bool abortAfterCommit)
    {
        using var cancellation = new CancellationTokenSource();
        var before = BuildInfo(title: "Weekly standup");
        var after = before with { Title = "Weekly standup (one moved)" };
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>()).Returns([before]);
        _inner.GetEventInfoAsync(before.Id, Arg.Any<CancellationToken>()).Returns(call => { call.Arg<CancellationToken>().ThrowIfCancellationRequested(); return after; });

        var sut = CreateSut();
        await WarmAsync(sut);

        var occurrence = Instant.FromUtc(2026, 6, 8, 10, 0);
        var dto = new OverrideOccurrenceDto(
            Instant.FromUtc(2026, 6, 8, 14, 0), Instant.FromUtc(2026, 6, 8, 15, 0),
            null, null, null, null);
        _inner.When(inner => inner.OverrideOccurrenceAsync(before.Id, occurrence, dto, cancellation.Token))
            .Do(_ => { if (abortAfterCommit) cancellation.Cancel(); });
        await sut.OverrideOccurrenceAsync(before.Id, occurrence, dto, cancellation.Token);
        sut.IsWarmedUp.Should().BeTrue();

        await _inner.Received(1).OverrideOccurrenceAsync(
            before.Id, occurrence, dto, cancellation.Token);
        var reloaded = await sut.GetEventInfoAsync(before.Id);
        reloaded!.Title.Should().Be(after.Title, because: "the parent entry is reloaded after a per-occurrence write");
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteEventAsync_TombstonesMissingEntry(bool abortAfterCommit)
    {
        using var cancellation = new CancellationTokenSource();
        var info = BuildInfo(title: "Deleted");
        _inner.GetAllEventInfosAsync(Arg.Any<CancellationToken>())
            .Returns([info]);
        _inner.GetEventInfoAsync(info.Id, Arg.Any<CancellationToken>())
            .Returns(call => { call.Arg<CancellationToken>().ThrowIfCancellationRequested(); return (CalendarEventInfo?)null; });

        var sut = CreateSut();
        await WarmAsync(sut);

        _inner.When(inner => inner.DeleteEventAsync(info.Id, cancellation.Token))
            .Do(_ => { if (abortAfterCommit) cancellation.Cancel(); });
        await sut.DeleteEventAsync(info.Id, cancellation.Token);
        sut.IsWarmedUp.Should().BeTrue();

        sut.ContainsKey(info.Id).Should().BeFalse();
        await _inner.Received(1).DeleteEventAsync(info.Id, cancellation.Token);
    }

    private static CalendarEventInfo BuildInfo(
        Guid? teamId = null,
        string title = "Test",
        Instant? start = null,
        Instant? end = null) => new(
            Id: Guid.NewGuid(),
            Title: title,
            Description: null,
            Location: null,
            LocationUrl: null,
            OwningTeamId: teamId ?? Guid.NewGuid(),
            StartUtc: start ?? Instant.FromUtc(2026, 6, 1, 10, 0),
            EndUtc: end ?? Instant.FromUtc(2026, 6, 1, 11, 0),
            IsAllDay: false,
            RecurrenceRule: null,
            RecurrenceTimezone: null,
            RecurrenceUntilUtc: null,
            CreatedAt: Instant.FromUtc(2026, 5, 1, 0, 0),
            UpdatedAt: Instant.FromUtc(2026, 5, 1, 0, 0),
            Exceptions: []);
}
