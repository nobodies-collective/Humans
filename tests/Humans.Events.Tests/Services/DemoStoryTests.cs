using Humans.Base.Models;
using Microsoft.Extensions.Configuration;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Camps.Contracts;
using Humans.Email.Contracts;
using Humans.Events.Services.Dtos;
using Humans.Events.Data;
using Humans.Events.Domain;
using Humans.Events.Models;
using Humans.Events.Services;
using Humans.Events.Services.Demo;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Events.Tests.Services;

public sealed class DemoStoryTests : IDisposable
{
    private readonly TestDbContextFactory<EventGuideDbContext> _factory = new(TestDbOptions.InMemory<EventGuideDbContext>());
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ICampService _camps = Substitute.For<ICampService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly FakeCurrentUserContext _current = new();
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 5, 5, 12, 0));
    private readonly EventSettingsInfo _event = BurnFixtures.Burn(year: 2026);
    private readonly Guid _actor = Guid.NewGuid();
    private readonly Guid _person = Guid.NewGuid();
    private readonly Guid _lead = Guid.NewGuid();
    private readonly Guid _campId = Guid.NewGuid();
    private readonly EventCategory _category = new() { Id = Guid.NewGuid(), Name = "Demo category", Slug = "demo" };
    private readonly EventVenue _venue = new() { Id = Guid.NewGuid(), Name = "Demo venue" };
    private readonly ServiceProvider _provider;
    private readonly CachingEventService _cached;
    private readonly EventsCaller _caller;
    private readonly Dictionary<string, Guid> _made = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _planned = new(StringComparer.Ordinal);

    public DemoStoryTests()
    {
        _settings.GetEventSettingsByIdAsync(_event.Id, Arg.Any<CancellationToken>()).Returns(_event);
        _caller = new EventsCaller(_current, _roles);
        foreach (var id in new[] { _actor, _person, _lead })
            _users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(new ValueTask<UserInfo?>(
                UserFixtures.MakeUserInfo(id) with { IsFake = id != _actor }));
        _roles.IsUserAdminAsync(_actor, Arg.Any<CancellationToken>()).Returns(true);
        var season = new CampSeasonInfo(Guid.NewGuid(), _campId, null, "Demo barrio", "", "en", [],
            default, default, default, default, 1, null, null, null, 0, null, null)
        { EventSettingsId = _event.Id };
        var camp = new CampInfo(_campId, "demo-barrio", "demo@localhost", "", false, 0, [season]) { LeadUserIds = [_lead] };
        _camps.GetCampByIdAsync(_campId, Arg.Any<CancellationToken>()).Returns(camp);
        _camps.GetCampsForEventAsync(_event.Id, Arg.Any<CancellationToken>()).Returns([camp]);
        var localizer = new StringLocalizer<EventsResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance));
        var inner = new EventService(new EventRepository(_factory), _settings, _users, _camps,
            Substitute.For<IAuditLogService>(), _email, new EventsEmails(localizer, NullLogger<EventsEmails>.Instance),
            _clock, _caller, new ConfigurationBuilder().Build(), NullLogger<EventService>.Instance, localizer);
        var services = new ServiceCollection();
        services.AddKeyedScoped<IEventManagement>(CachingEventService.InnerServiceKey, (_, _) => inner);
        _provider = services.BuildServiceProvider();
        _cached = new CachingEventService(_provider.GetRequiredService<IServiceScopeFactory>(), _clock, NullLogger<CachingEventService>.Instance);
    }

    [HumansFact]
    public async Task Tell_InterruptedApproval_PreservesBadgeFixtures()
    {
        await SeedConfigurationAsync();
        var world = World(key => key.EndsWith(":personal-approved", StringComparison.Ordinal) && !_made.ContainsKey(key));
        var story = Story();
        await FluentActions.Awaiting(() => story.TellAsync(world, CancellationToken.None)).Should().ThrowAsync<IOException>();
        world = World(_ => false);
        await story.TellAsync(world, CancellationToken.None);
        var rows = await _cached.GetAllEventsForDashboardAsync();
        rows.Should().HaveCount(4);
        rows.Count(e => e.Status == EventStatus.Approved).Should().Be(2);
        var editable = rows.Single(e => e.CampId is null && e.Status == EventStatus.Pending);
        (await _cached.ResubmitAsync(editable.Id, new EventEdit(editable.CategoryId, editable.GuideSharedVenueId,
            "Tester title", editable.Description, editable.StartAt, editable.DurationMinutes, null, null, false, null, null))).ErrorKey.Should().BeNull();
        await story.TellAsync(world, CancellationToken.None);
        (await _cached.GetUserEventAsync(editable.Id, _person))!.Title.Should().Be("Tester title");
        (await _cached.GetUserEventAsync(editable.Id, _person))!.CanEdit.Should().BeTrue();
        var queued = (await _cached.GetEventsByStatusAsync(EventStatus.Pending)).Single(e => e.CampId != null);
        queued.DuplicateCandidates.Should().ContainSingle();
        var schedule = await new EventGuidePageBuilder(_cached, _settings, _camps).BuildScheduleAsync(_person);
        schedule.DayGroups.SelectMany(g => g.Items).Should().HaveCount(2).And.OnlyContain(i => i.HasConflict);
        _made.Should().HaveCount(6);
        await using var db = await _factory.CreateDbContextAsync();
        (await db.EventModerationActions.ToListAsync()).Should().HaveCount(2).And.OnlyContain(a => a.ActorUserId == _actor);
        _email.ReceivedCalls().Should().BeEmpty();

        var unrelatedId = Guid.NewGuid();
        db.Events.Add(new Event
        {
            Id = unrelatedId,
            SubmitterUserId = _person,
            CategoryId = _category.Id,
            GuideSharedVenueId = _venue.Id,
            EventSettingsId = _event.Id,
            Title = "Unrelated",
            Status = EventStatus.Pending,
        });
        await db.SaveChangesAsync();
        await story.RetireAsync(world, CancellationToken.None);
        await story.RetireAsync(world, CancellationToken.None);

        (await _cached.GetApprovedEventsAsync(null, null, null, null, [])).Should().BeEmpty();
        (await db.EventFavourites.CountAsync()).Should().Be(2);
        (await new EventGuidePageBuilder(_cached, _settings, _camps).BuildScheduleAsync(_person)).DayGroups.Should().BeEmpty();
        (await _cached.GetEventForModerationAsync(unrelatedId))!.Status.Should().Be(EventStatus.Pending);
        (await db.EventModerationActions.CountAsync()).Should().Be(6);
        (await _cached.GetAllEventsForDashboardAsync()).Where(e => e.Id != unrelatedId)
            .Should().OnlyContain(e => e.Status == EventStatus.Withdrawn);
    }

    [HumansFact]
    public async Task Tell_ClosedWindow_PreservesConfiguration()
    {
        await SeedConfigurationAsync();
        await using var db = await _factory.CreateDbContextAsync();
        var config = await db.EventGuideSettings.SingleAsync();
        config.SubmissionWindow = config.SubmissionWindow with { ClosesAt = _clock.GetCurrentInstant() - Duration.FromHours(1) };
        await db.SaveChangesAsync();
        var world = World(_ => false);

        await Story().TellAsync(world, CancellationToken.None);

        (await db.Events.CountAsync()).Should().Be(0);
        (await _cached.GetGuideSettingsAsync())!.SubmissionWindow.Should().Be(config.SubmissionWindow);
        world.Received(1).Report(Arg.Is<string>(line => line.Contains("configuration", StringComparison.Ordinal)));
    }

    [HumansFact]
    public async Task Tell_NamedNonManager_CannotBorrowAmbientAdmin()
    {
        await SeedConfigurationAsync();
        var ambient = Guid.NewGuid();
        _current.AsUser(ambient);
        _roles.IsUserAdminAsync(ambient, Arg.Any<CancellationToken>()).Returns(true);
        _roles.IsUserAdminAsync(_actor, Arg.Any<CancellationToken>()).Returns(false);

        await FluentActions.Awaiting(() => Story().TellAsync(World(_ => false), CancellationToken.None))
            .Should().ThrowAsync<AccessDeniedException>();

        (await _cached.GetAllEventsForDashboardAsync()).Should().BeEmpty();
    }

    private EventsDemoStory Story() => new(_cached, _caller, _settings, _camps, _users, _clock);

    private async Task SeedConfigurationAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.EventCategories.Add(_category);
        db.EventVenues.Add(_venue);
        db.EventGuideSettings.Add(new EventGuideSettings
        {
            Id = Guid.NewGuid(),
            EventSettingsId = _event.Id,
            SubmissionWindow = new OpenWindow(_clock.GetCurrentInstant() - Duration.FromDays(1), _clock.GetCurrentInstant() + Duration.FromDays(1)),
            MaxPrintSlots = 20,
        });
        await db.SaveChangesAsync();
    }

    private IDemoWorld World(Func<string, bool> interrupt)
    {
        var world = Substitute.For<IDemoWorld>();
        world.ActorUserId.Returns(_actor);
        world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var prefix = call.Arg<string>();
            IReadOnlyDictionary<string, Guid> rows = string.Equals(prefix, DemoCast.HumanKeyPrefix, StringComparison.Ordinal)
                ? new Dictionary<string, Guid>(StringComparer.Ordinal) { [DemoCast.HumanKey(11)] = _person, [DemoCast.HumanKey(12)] = _lead }
                : prefix.StartsWith("camps:", StringComparison.Ordinal)
                    ? new Dictionary<string, Guid>(StringComparer.Ordinal) { [$"camps:camp:{_event.Id:N}:moon"] = _campId }
                    : _made.Where(p => p.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            return Task.FromResult(rows);
        });
        world.EnsureAsync(Arg.Any<string>(), Arg.Any<Func<Guid, CancellationToken, Task<bool>>>(),
            Arg.Any<Func<Guid, CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var key = call.Arg<string>();
            var ct = call.Arg<CancellationToken>();
            if (_made.TryGetValue(key, out var existing)
                && await call.ArgAt<Func<Guid, CancellationToken, Task<bool>>>(1)(existing, ct)) return existing;
            if (!_planned.TryGetValue(key, out var id)) _planned[key] = id = Guid.NewGuid();
            var created = await call.ArgAt<Func<Guid, CancellationToken, Task<Guid>>>(2)(id, ct);
            if (interrupt(key)) throw new IOException("Ledger update interrupted");
            _made[key] = created;
            return created;
        });
        return world;
    }

    public void Dispose() => _provider.Dispose();
}
