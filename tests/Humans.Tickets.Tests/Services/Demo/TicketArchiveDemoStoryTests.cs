using AwesomeAssertions;
using Humans.Base.Demo;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain;
using Humans.Tickets.Services.Demo;
using Humans.Tickets.Services.Stores;
using Humans.Users.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Demo;

public sealed class TicketArchiveDemoStoryTests
{
    private const string PastEvent = "settings:event:last-year";
    private static readonly EventSettingsInfo Event = new(Guid.NewGuid(), "Last year", 2026, "Europe/Madrid", new LocalDate(2026, 7, 7),
        -45, 6, 18, new Dictionary<int, int>(), null, null);

    private readonly TestDbContextFactory<TicketsDbContext> _factory = new(TestDbOptions.InMemory<TicketsDbContext>());
    private readonly Dictionary<string, Guid> _made = new(StringComparer.Ordinal) { [PastEvent] = Event.Id };
    private readonly IDemoWorld _world = Substitute.For<IDemoWorld>();
    private readonly TicketRepository _repository;
    private readonly TicketArchiveDemoStory _story;

    public TicketArchiveDemoStoryTests()
    {
        using (var ctx = _factory.CreateDbContext())
        {
            ctx.TicketSyncStates.Add(new TicketSyncState { Id = 1 });
            ctx.SaveChanges();
        }

        var clock = new FakeClock(Instant.FromUtc(2026, 12, 20, 12, 0));
        _repository = new TicketRepository(_factory, clock);
        var users = Substitute.For<IUserService>();
        foreach (var number in Enumerable.Range(1, 20))
        {
            var id = _made[DemoCast.HumanKey(number)] = Guid.NewGuid();
            var user = new User { Id = id, BurnerName = $"Demo {number}", FirstName = $"Demo{number}", LastName = "Cast" };
            users.GetUserInfoAsync(id, Arg.Any<CancellationToken>())
                .Returns(UserInfo.Create(user, [], [], UserFixtures.Profile()).WithEmail($"demo-{number}@localhost"));
        }

        _world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ci => _made
            .Where(p => p.Key.StartsWith(ci.Arg<string>(), StringComparison.Ordinal))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal));
        _world.EnsureAsync(Arg.Any<string>(), Arg.Any<Func<Guid, CancellationToken, Task<bool>>>(),
            Arg.Any<Func<Guid, CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>()).Returns(async ci =>
        {
            var key = ci.Arg<string>();
            if (_made.TryGetValue(key, out var made) && await ci.Arg<Func<Guid, CancellationToken, Task<bool>>>()(made, CancellationToken.None))
                return made;
            return _made[key] = await ci.Arg<Func<Guid, CancellationToken, Task<Guid>>>()(Guid.NewGuid(), CancellationToken.None);
        });

        var settings = Substitute.For<ISettingsService>();
        settings.GetEventSettingsByIdAsync(Event.Id, Arg.Any<CancellationToken>()).Returns(Event);
        var reads = new CachingTicketQueryService(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            clock, NullLogger<CachingTicketQueryService>.Instance);
        _story = new TicketArchiveDemoStory(new TicketArchiveDemoWrites(_repository, reads), settings, users);
    }

    [HumansFact]
    public async Task Tell_PastEvent_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var orders = await _repository.GetAllOrdersWithAttendeesAsync();
        orders.Select(o => o.PaymentStatus).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketPaymentStatus>());
        orders.SelectMany(o => o.Attendees).Select(a => a.Status).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketAttendeeStatus>());
        orders.Should().Contain(o => o.MatchedUserId == null).And.Contain(o => o.DonationAmount > 0).And.Contain(o => o.DiscountCode != null);
        orders.Should().OnlyContain(o => o.PurchasedAt < Instant.FromUtc(2026, 7, 7, 0, 0) && o.BuyerEmail.EndsWith("@localhost", StringComparison.Ordinal));
        var state = await _repository.GetSyncStateAsync();
        (await _repository.GetUnmatchedActiveAttendeesAsync(state!.VendorEventId)).Should().HaveCount(4);
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await _repository.GetAllOrdersWithAttendeesAsync();

        await _story.TellAsync(_world, CancellationToken.None);

        (await _repository.GetAllOrdersWithAttendeesAsync()).Select(o => o.Id).Should().BeEquivalentTo(before.Select(o => o.Id));
    }

    [HumansFact]
    public async Task Tell_RealHistory_AddsNothing()
    {
        await _repository.AddArchivedOrdersAsync("ev_real", [new TicketOrder { Id = Guid.NewGuid(), VendorOrderId = "or_1", VendorEventId = "ev_real" }]);

        await _story.TellAsync(_world, CancellationToken.None);

        (await _repository.GetAllOrdersWithAttendeesAsync()).Should().ContainSingle();
        (await _repository.GetSyncStateAsync())!.VendorEventId.Should().Be("ev_real");
        _world.Received(1).Report(Arg.Is<string>(l => l.Contains("holds real orders", StringComparison.Ordinal)));
    }

    [HumansFact]
    public async Task Tell_NewGeneration_AddsItsOwnOrders()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var first = (await _repository.GetAllOrdersWithAttendeesAsync()).Count;
        await _story.RetireAsync(_world, CancellationToken.None);
        _made.Remove("tickets-archive:orders");
        _world.Generation.Returns(2);

        await _story.TellAsync(_world, CancellationToken.None);

        (await _repository.GetAllOrdersWithAttendeesAsync()).Should().HaveCount(first * 2);
        await _world.Received(1).MarkLeftBehindAsync("tickets-archive:orders", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
