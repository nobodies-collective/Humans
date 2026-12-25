using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Demo;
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

    private readonly FakeClock _clock = new(Now);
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
        _gate.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new GateSettingsDto(Now, CutoffConfigured: true));
        _tickets.GetIssuedTicketsForEventAsync(Event.Id, Arg.Any<CancellationToken>()).Returns(
        [
            .. new[] { 1, 2, 3, 5, 7, 10, 11, 15, 20, 33, 40 }.Select(n => Ticket(_world.Human(n), _world.Human(n), $"Adult {n}")),
            Ticket(_world.Human(36), _world.Human(36), "Adult 36", valid: false),
            Ticket(null, _world.Human(2), "Nilo Arroyo"),
            Ticket(null, _world.Human(2), "Vera Arroyo"),
        ]);
        _story = new GateDemoStory(settings, _tickets, _gate,
            new GateDemoWrites(_repository, _participation, Substitute.For<IAuditLogService>(), _clock), _clock);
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
    public async Task Tell_AfterAttendanceFailed_MarksTheGuest()
    {
        // As the real ledger does: an entry cut off before it was made runs again under the same id.
        var planned = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var world = Substitute.For<IDemoWorld>();
        world.MadeAsync(default!, default).ReturnsForAnyArgs(ci => _world.MadeAsync(ci.Arg<string>(), CancellationToken.None));
        world.EnsureAsync(default!, default!, default!, default).ReturnsForAnyArgs(ci =>
        {
            planned.TryAdd(ci.Arg<string>(), Guid.NewGuid());
            return ci.ArgAt<Func<Guid, CancellationToken, Task<Guid>>>(2)(planned[ci.Arg<string>()], CancellationToken.None);
        });
        _participation.RecordParticipationAsync(_world.Human(1), Event.Id, ParticipationStatus.Attended, Arg.Any<Instant?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new InvalidOperationException("cut off")), _ => Task.CompletedTask);
        await FluentActions.Awaiting(() => _story.TellAsync(world, CancellationToken.None)).Should().ThrowAsync<InvalidOperationException>().WithMessage("cut off");
        var arrivedAt = (await ScansAsync()).Single().OccurredAt;
        _clock.AdvanceHours(1);

        await _story.TellAsync(world, CancellationToken.None);

        await _participation.Received(2).RecordParticipationAsync(_world.Human(1), Event.Id, ParticipationStatus.Attended,
            arrivedAt, Arg.Any<CancellationToken>());
        (await ScansAsync()).Select(s => s.Id).Should().BeEquivalentTo(planned.Values);
    }

    [HumansFact]
    public async Task Tell_NoTicketsNorEntryTime_SaysSo()
    {
        _tickets.GetIssuedTicketsForEventAsync(Event.Id, Arg.Any<CancellationToken>()).Returns([]);
        _gate.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new GateSettingsDto(Instant.MinValue, CutoffConfigured: false));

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
