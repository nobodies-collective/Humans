using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Settings.Contracts;
using Humans.Settings.Data;
using Humans.Settings.Services;
using Humans.Settings.Services.Demo;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;

namespace Humans.Settings.Tests;

public sealed class SettingsDemoStoryTests
{
    private readonly FakeDemoWorld _world = new();
    private readonly CachingSettingsService _settings;
    private readonly SettingsDemoStory _story;

    public SettingsDemoStoryTests()
    {
        var repository = new Repository(new TestDbContextFactory<SettingsDbContext>(TestDbOptions.InMemory<SettingsDbContext>()));
        var clock = Substitute.For<IClock>();
        clock.GetCurrentInstant().Returns(Instant.FromUtc(2027, 5, 1, 12, 0));
        var services = new ServiceCollection();
        services.AddKeyedScoped<ISettingsWriteService>(CachingSettingsService.InnerServiceKey, (_, _) => new Service(
            repository, Substitute.For<IAuditLogService>(), [], _settings!, clock, new FakeCurrentUserContext(),
            NullLogger<Service>.Instance));
        _settings = new CachingSettingsService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<CachingSettingsService>.Instance);
        _story = new SettingsDemoStory(_settings, _settings);
    }

    [HumansFact]
    public async Task Tell_OnlyActiveEvent_SurroundsIt()
    {
        var active = await MakeActiveAsync();

        await _story.TellAsync(_world, CancellationToken.None);

        var events = (await _settings.GetAllEventSettingsAsync()).OrderBy(e => e.GateOpeningDate).ToList();
        events.Select(e => e.EventName).Should().Equal(
            "Last Summer's Fair (demo)", "Demo Event", "Autumn Embers (demo)", "Spring Thaw (demo)", "Next Summer's Fair (demo)");
        events.Should().ContainSingle(e => e.IsOffSeason).Which.EventName.Should().StartWith("Last");
        _settings.GetActiveEventSettings().Should().BeEquivalentTo(active);
        _world.Lines.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await MakeActiveAsync();
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await _settings.GetAllEventSettingsAsync();
        var made = _world.Created.Count;

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().HaveCount(made);
        (await _settings.GetAllEventSettingsAsync()).Should().BeEquivalentTo(before);
    }

    /// <summary>Imported ticket orders are matched to events by date, so an extra event could take them.</summary>
    [HumansFact]
    public async Task Tell_DatabaseWithOtherEvents_AddsNone()
    {
        await MakeActiveAsync(new LocalDate(2026, 7, 7));
        await MakeActiveAsync();

        await _story.TellAsync(_world, CancellationToken.None);

        (await _settings.GetAllEventSettingsAsync()).Should().HaveCount(2);
        _world.Lines.Should().ContainSingle().Which.Should().Contain("events of its own");
    }

    [HumansFact]
    public async Task Tell_AfterReset_TakesOverItsEvents()
    {
        await MakeActiveAsync();
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await _settings.GetAllEventSettingsAsync();
        await _story.RetireAsync(_world, CancellationToken.None);

        await _story.TellAsync(new FakeDemoWorld(), CancellationToken.None);

        (await _settings.GetAllEventSettingsAsync()).Should().BeEquivalentTo(before);
    }

    [HumansFact]
    public async Task Retire_EventMadeActive_IsLeftBehind()
    {
        await MakeActiveAsync();
        await _story.TellAsync(_world, CancellationToken.None);
        var spring = (await _settings.GetAllEventSettingsAsync()).Single(e => e.EventName.StartsWith("Spring", StringComparison.Ordinal));
        await _settings.CreateActiveEventAsync(spring);

        await _story.RetireAsync(_world, CancellationToken.None);

        _world.Ended.Should().HaveCount(4);
        _world.Ended.Should().ContainSingle(e => e.Value != null).Which.Key.Should().Be("settings:event:spring");
    }

    private async Task<EventSettingsInfo> MakeActiveAsync(LocalDate? gate = null)
    {
        var opens = gate ?? new LocalDate(2027, 7, 6);
        await _settings.CreateActiveEventAsync(new EventSettingsInfo(Guid.NewGuid(), "Demo Event", opens.Year, "Europe/Madrid", opens,
            BuildStartOffset: -45, EventEndOffset: 6, StrikeEndOffset: 18, new Dictionary<int, int>(), null, null));
        return _settings.GetActiveEventSettings()!;
    }
}
