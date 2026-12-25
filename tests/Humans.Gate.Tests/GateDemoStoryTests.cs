using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Gate.Data;
using Humans.Gate.Domain;
using Humans.Gate.Services;
using Humans.Gate.Services.Demo;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Gate.Tests;

public sealed class GateDemoStoryTests
{
    private static readonly Instant Now = Instant.FromUtc(2027, 6, 20, 12, 0);
    private static readonly EventSettingsInfo Event = new(Guid.NewGuid(), "Demo Event", 2027, "Europe/Madrid",
        new LocalDate(2027, 7, 6), -45, 6, 18, new Dictionary<int, int>(), null, null);

    private readonly FakeDemoWorld _world = new();
    private readonly ITicketWrite _participation = Substitute.For<ITicketWrite>();
    private readonly ITicketGateLookup _tickets = Substitute.For<ITicketGateLookup>();
    private readonly IGateService _gate = Substitute.For<IGateService>();
    private readonly GateRepository _repository = new(new TestDbContextFactory<GateDbContext>(TestDbOptions.InMemory<GateDbContext>()));
    private readonly GateDemoStory _story;

    public GateDemoStoryTests()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.GetActiveEventSettings().Returns(Event);
        var clock = new FakeClock(Now);
        _gate.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new GateSettingsDto(Now, IsCutoffConfigured: true));
        _tickets.GetIssuedTicketsForEventAsync(Event.Id, Arg.Any<CancellationToken>()).Returns(
        [
            .. new[] { 1, 2, 3, 5, 7, 10, 11, 15, 20, 33, 40 }.Select(n => Ticket(_world.Human(n), _world.Human(n), $"Adult {n}")),
            Ticket(_world.Human(36), _world.Human(36), "Adult 36", valid: false),
            Ticket(null, _world.Human(2), "Nilo Arroyo"),
            Ticket(null, _world.Human(2), "Vera Arroyo"),
        ]);
        _story = new GateDemoStory(settings, _tickets, _gate,
            new GateDemoWrites(_repository, _participation, Substitute.For<IAuditLogService>(), clock), clock);
    }

    [HumansFact]
    public async Task Tell_SoldTickets_ShowsEveryVerdict()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var scans = await ScansAsync();
        scans.Select(s => s.Verdict).Distinct().Should().BeEquivalentTo(Enum.GetValues<GateVerdict>());
        scans.Should().ContainSingle(s => s.UndoneAt != null).And.OnlyContain(s => s.OccurredAt < Now);
        scans.Where(s => s.IsLiveAdmit).Select(s => s.Barcode).Should().OnlyHaveUniqueItems();
        await _participation.Received(1).RecordParticipationAsync(_world.Human(1), Event.Id, ParticipationStatus.Attended,
            Arg.Is<Instant?>(at => at < Now), Arg.Any<CancellationToken>());
        await _participation.DidNotReceive().RecordParticipationAsync(_world.Human(40), Arg.Any<Guid>(),
            Arg.Any<ParticipationStatus>(), Arg.Any<Instant?>(), Arg.Any<CancellationToken>());
        _world.Lines.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await ScansAsync();
        _participation.ClearReceivedCalls();

        await _story.TellAsync(_world, CancellationToken.None);

        (await ScansAsync()).Should().BeEquivalentTo(before);
        _participation.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task Tell_NoTicketsNorEntryTime_SaysSo()
    {
        _tickets.GetIssuedTicketsForEventAsync(Event.Id, Arg.Any<CancellationToken>()).Returns([]);
        _gate.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new GateSettingsDto(Instant.MinValue, IsCutoffConfigured: false));

        await _story.TellAsync(_world, CancellationToken.None);

        (await ScansAsync()).Should().BeEmpty();
        _world.Lines.Should().HaveCount(2);
    }

    [HumansFact]
    public async Task Retire_ToldStory_UndoesItsAdmits()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await _story.RetireAsync(_world, CancellationToken.None);

        (await ScansAsync()).Should().NotContain(s => s.IsLiveAdmit);
        await _participation.Received(1).UndoCheckInAsync(_world.Human(1), Event.Id, Arg.Any<CancellationToken>());
        _world.Ended.Should().HaveSameCount(_world.Created);
    }

    private Task<IReadOnlyList<GateScanEvent>> ScansAsync() => _repository.GetScansSinceAsync(Instant.MinValue);

    private static IssuedTicketInfo Ticket(Guid? holder, Guid entry, string name, bool valid = true)
    {
        var id = Guid.NewGuid();
        return new IssuedTicketInfo(id, Event.Id, id.ToString("N"), name, holder, entry, "General sale", valid);
    }
}
