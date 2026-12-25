using AwesomeAssertions;
using Humans.Base.Configuration;
using Humans.Base.Demo;
using Humans.Email.Contracts;
using Humans.Grants.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Tickets.Services.Delivery;
using Humans.Tickets.Services.Demo;
using Humans.Tickets.Tests.Infrastructure;
using Humans.Tickets.Tests.Services.Checkout;
using Humans.Users.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Demo;

public sealed class TicketsDemoStoryTests : CheckoutServiceFixture
{
    private readonly List<EmailMessage> _sent = [];
    private readonly Guid _program = Guid.NewGuid();
    private readonly FakeWorld _world;
    private readonly TicketsDemoStory _story;
    private readonly DemoTicketingPlatform _demoPlatform;
    private readonly ITicketService _tickets = Substitute.For<ITicketService>();

    public TicketsDemoStoryTests()
    {
        _repo.Settings.Clear();
        _world = new FakeWorld(_adminId);
        _world.Made[$"grants:program:{_event.Id:N}"] = _program;
        MakeCast();
        _grants.GetActiveGrantsAsync(_world.Made[DemoCast.HumanKey(11)], Arg.Any<CancellationToken>())
            .Returns([new ActiveGrantInfo(_program, _event.Id, Now)]);
        _email.SendAsync(Arg.Do<EmailMessage>(_sent.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var clock = new DemoClock();
        _demoPlatform = new DemoTicketingPlatform(_repo, _clock);
        var localizer = Substitute.For<IStringLocalizer<TicketsResource>>().AddFormatting();
        localizer[Arg.Any<string>()].Returns(ci => new LocalizedString(ci.Arg<string>(), ci.Arg<string>()));
        var participation = new TicketHolderParticipation(
            _repo, _users, _participations, _tickets, NullLogger<TicketHolderParticipation>.Instance);
        var checkout = new TicketCheckoutService(_repo, [_demoPlatform], _grants, _settings, _users, _provisioning, _userEmails,
            _preferenceReads, _preferences, _email, TestTicketsEmails.Create(), [], _gate, _rules, localizer, _audit,
            clock, _holdings, participation, TestTicketsCaller.Create(Caller, _callerRoles), NullLogger<TicketCheckoutService>.Instance);
        var email = Options.Create(new EmailSettings { BaseUrl = TestTicketsEmails.BaseUrl });
        var delivery = new TicketDeliveryService(checkout, _settings, _users, _email, TestTicketsEmails.Create(),
            TestTicketCodeImages.Create(), clock, _audit, email, NullLogger<TicketDeliveryService>.Instance);
        _story = new TicketsDemoStory(
            new DemoCheckout(clock, checkout, delivery), _demoPlatform, _participations, _tickets, _settings, _users, email, _clock);
    }

    private void MakeCast()
    {
        foreach (var number in Enumerable.Range(1, DemoCast.Size))
            _world.Made[DemoCast.HumanKey(number)] = CastMember(number);
    }

    private Guid CastMember(int number)
    {
        var address = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"demo-{_world.Generation}-{number:D3}@localhost");
        var id = Human(address, $"Demo{number}", "Cast");
        var user = new User { Id = id, BurnerName = $"Demo {number}", FirstName = $"Demo{number}", LastName = "Cast" };
        _users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(
            UserInfo.Create(user, [], [], UserFixtures.Profile()).WithEmail(address) with { IsFake = number % 10 != 0 });
        return id;
    }

    [HumansFact]
    public async Task Tell_ActiveEvent_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        _world.Lines.Should().BeEmpty();
        // An order is Created only while its platform order is being opened.
        _repo.Orders.Select(o => o.State).Distinct().Should().BeEquivalentTo(
            Enum.GetValues<TicketCheckoutOrderState>().Except([TicketCheckoutOrderState.Created]));
        _repo.Tickets.Select(t => t.State).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketCheckoutTicketState>());
        _repo.Tickets.Select(t => t.Kind).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketHolderKind>());
        _repo.Offers.Select(o => o.State).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketResaleOfferState>());
        _repo.CompanionRequests.Select(r => r.State).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketCompanionRequestState>());
        _repo.Refunds.Select(r => r.Refund.State).Distinct().Should().BeEquivalentTo(Enum.GetValues<RefundState>());
        _repo.Orders.Should().Contain(o => o.ChargedBackMinor > 0);
        _repo.Orders.SelectMany(o => o.Lines).Should().Contain(l => l.Kind == OrderLineKind.Donation);
        _repo.Tickets.Should().Contain(t => t.ClassLabel == "Demo crew");
        _repo.Orders.Should().OnlyContain(o => o.CreatedAt <= Now && o.CreatedAt > Now - Duration.FromDays(31));
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = Snapshot();
        _audit.ClearReceivedCalls();
        _sent.Clear();

        await _story.TellAsync(_world, CancellationToken.None);

        Snapshot().Should().Equal(before);
        _audit.ReceivedCalls().Should().BeEmpty();
        _sent.Should().BeEmpty();
        _world.Lines.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Tell_CutOffAfterEveryRow_TellsSameStory()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var whole = Shape();
        var rows = _world.Made.Count;
        Forget();

        _world.CutOffOnce = true;
        var runs = 0;
        while (await CutOffAsync())
            (++runs).Should().BeLessThan(rows);

        Shape().Should().Equal(whole);
    }

    [HumansFact]
    public async Task Tell_Always_MailsOnlyTestAddresses()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        _sent.Should().NotBeEmpty().And.OnlyContain(m => m.RecipientEmail.EndsWith("@localhost", StringComparison.Ordinal));
        _provisioning.ReceivedCalls().Should().BeEmpty();
        _platform.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task Tell_EventSellsElsewhere_LeavesItAlone()
    {
        _repo.Settings.Add(_ticketing);

        await _story.TellAsync(_world, CancellationToken.None);
        await _story.RetireAsync(_world, CancellationToken.None);

        _repo.Settings.Should().Equal(_ticketing);
        _ticketing.Mode.Should().Be(TicketSalesMode.Open);
        _repo.Orders.Should().BeEmpty();
        _world.Lines.Should().ContainSingle().Which.Should().Contain("already sells through test");
    }

    [HumansFact]
    public async Task Tell_NoActiveEvent_SaysSo()
    {
        _settings.GetActiveEventSettings().Returns((EventSettingsInfo?)null);

        await _story.TellAsync(_world, CancellationToken.None);

        _repo.Settings.Should().BeEmpty();
        _world.Lines.Should().ContainSingle().Which.Should().Contain("no active event");
    }

    [HumansFact]
    public async Task Tell_SettingsEvents_ShowsEverySalesMode()
    {
        foreach (var (slug, year) in new[] { ("last-year", 2026), ("thaw", 2027), ("embers", 2027), ("next-year", 2028) })
        {
            var evt = _event with { Id = Guid.NewGuid(), EventName = slug, Year = year, GateOpeningDate = new LocalDate(year, 6, 1) };
            _settings.GetEventSettingsByIdAsync(evt.Id, Arg.Any<CancellationToken>()).Returns(evt);
            _world.Made[$"settings:event:{slug}"] = evt.Id;
        }

        await _story.TellAsync(_world, CancellationToken.None);
        var before = Snapshot();
        await _story.TellAsync(_world, CancellationToken.None);

        _repo.Settings.Select(s => s.Mode).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketSalesMode>());
        _repo.Settings.Should().ContainSingle(s => s.CancelledAt != null);
        var past = _repo.Settings.Single(s => s.EventSettingsId == _world.Made["settings:event:last-year"]);
        _repo.Orders.Where(o => o.TicketingSettingsId == past.Id).Should().HaveCount(2)
            .And.OnlyContain(o => o.CreatedAt < Instant.FromUtc(2026, 6, 1, 0, 0));
        Snapshot().Should().Equal(before);
        _world.Lines.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Retire_ToldStory_EndsWhatItMade()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await _story.RetireAsync(_world, CancellationToken.None);

        _repo.Settings.Should().ContainSingle().Which.Mode.Should().Be(TicketSalesMode.Closed);
        _repo.Tickets.Should().NotContain(t => t.IsHeld);
        // Only the bank transfer stays: nobody can call back a payment on its way.
        _repo.Orders.Should().ContainSingle(o => o.IsOpen).Which.State.Should().Be(TicketCheckoutOrderState.Processing);
        _world.LeftBehind.Should().ContainSingle().Which.Should().EndWith(":bank-transfer");
        _world.Made.Keys.Should().NotContain(k => k.StartsWith("tickets:", StringComparison.Ordinal) && !k.EndsWith(":bank-transfer", StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task Tell_AfterReset_SellsOnSameSettings()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        await _story.RetireAsync(_world, CancellationToken.None);
        var first = _repo.Orders.Count;
        _world.LeftBehind.Clear();
        _world.Made.Keys.Where(k => k.StartsWith("tickets:", StringComparison.Ordinal)).ToList().ForEach(k => _world.Made.Remove(k));
        _world.Generation = 2;
        MakeCast();

        await _story.TellAsync(_world, CancellationToken.None);

        _repo.Settings.Should().ContainSingle().Which.Mode.Should().Be(TicketSalesMode.Open);
        _repo.Orders.Should().HaveCount(first * 2);
    }

    [HumansFact]
    public async Task GetStatus_ClosedOrder_StaysClosed()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        foreach (var order in _repo.Orders.Where(o => o.State is TicketCheckoutOrderState.Expired or TicketCheckoutOrderState.Cancelled))
            (await _demoPlatform.GetStatusAsync(order.PlatformOrderId!)).State.ToString().Should().Be(order.State.ToString());
        // The payment page is on whichever host the buyer opened, never on the configured one.
        _repo.Orders.Should().OnlyContain(o => o.PaymentUrl == null || o.PaymentUrl.StartsWith("/Tickets/Buy/Order/", StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task Recon_ToldStory_ShowsEveryDifference()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("QA");
        var recon = new TicketReconService(_repo, [_demoPlatform], environment, _clock, NullLogger<TicketReconService>.Instance);
        var from = Now - Duration.FromDays(35);

        var orders = (await recon.ReconcilePlatformAsync(DemoTicketingPlatform.PlatformKey, from, Now))!;
        var payments = (await recon.ReconcilePaymentsAsync(DemoTicketingPlatform.PlatformKey, from, Now))!;
        var unreadable = await recon.ReconcilePlatformAsync(DemoTicketingPlatform.PlatformKey, Now - Duration.FromDays(400), Now);

        orders.Error.Should().BeNull();
        // Tickets are issued with the payment, so a paid order without them is a fault, not a story.
        orders.Problems.SelectMany(r => r.Issues).Distinct().Should().BeEquivalentTo(
            Enum.GetValues<TicketReconIssue>().Except([TicketReconIssue.TicketsNotIssued]));
        payments.Error.Should().BeNull();
        payments.Problems.SelectMany(r => r.Issues).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketPaymentIssue>());
        payments.Payouts.SelectMany(r => r.Issues).Distinct().Should().BeEquivalentTo(Enum.GetValues<TicketPayoutIssue>());
        unreadable!.Error.Should().Contain("could not be read");
    }

    [HumansTheory]
    [Xunit.InlineData("Production", false)]
    [Xunit.InlineData("QA", true)]
    public void Register_Environment_DecidesDemoPlatform(string environment, bool registered)
    {
        var services = new ServiceCollection();
        services.AddTicketsDemo(new ConfigurationBuilder()
            .AddInMemoryCollection([new(HostDefaults.EnvironmentKey, environment)]).Build());

        services.Any(s => s.ServiceType == typeof(ITicketingPlatform)).Should().Be(registered);
        services.Any(s => s.ServiceType == typeof(IDemoStory)).Should().Be(registered);
    }

    private async Task<bool> CutOffAsync()
    {
        try
        {
            await _story.TellAsync(_world, CancellationToken.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>Starts over on an empty database, with the crowd still there.</summary>
    private void Forget()
    {
        _repo.Settings.Clear();
        _repo.Orders.Clear();
        _repo.Tickets.Clear();
        _repo.Refunds.Clear();
        _repo.Offers.Clear();
        _repo.CompanionRequests.Clear();
        _repo.Events.Clear();
        _repo.ClaimedPaid.Clear();
        foreach (var key in _world.Made.Keys.Where(k => k.StartsWith("tickets:", StringComparison.Ordinal)).ToList())
            _world.Made.Remove(key);
    }

    /// <summary>What the story made, without the ids and barcodes that differ between databases.</summary>
    private List<string> Shape() =>
    [
        .. _repo.Settings.Select(s => $"settings {s.Mode} {(s.CancelledAt is null ? "on" : "cancelled")}"),
        .. _repo.Orders.OrderBy(o => o.CreatedAt).ThenBy(o => o.BuyerName, StringComparer.Ordinal)
            .Select(o => $"order {o.BuyerName} {o.State} {o.TotalMinor} {o.RefundedMinor} {string.Join(',', _repo.Events.Where(e => e.OrderId == o.Id).Select(e => e.Kind).Order())}"),
        .. _repo.Tickets.Select(t => $"ticket {t.HolderName} {t.Kind} {t.State}").Order(StringComparer.Ordinal),
        .. _repo.Refunds.Select(r => $"refund {r.Refund.AmountMinor} {r.Refund.State}").Order(StringComparer.Ordinal),
        .. _repo.Offers.Select(o => $"offer {o.OfferedAt.ToUnixTimeSeconds()} {o.State}").Order(StringComparer.Ordinal),
        .. _repo.CompanionRequests.Select(r => $"companion {r.State}").Order(StringComparer.Ordinal),
    ];

    private List<string> Snapshot() =>
        [.. Shape(), .. _repo.Orders.Select(o => $"{o.Id} {o.UpdatedAt.ToUnixTimeTicks()}"), .. _repo.Events.Select(e => $"{e.Id}"), .. _world.Made.Select(p => $"{p.Key} {p.Value}")];

    /// <summary>The demo ledger, kept in memory: a cut-off row stays planned, as in the real one.</summary>
    private sealed class FakeWorld(Guid actor) : IDemoWorld
    {
        private readonly Dictionary<string, Guid> _planned = new(StringComparer.Ordinal);

        public Dictionary<string, Guid> Made { get; } = new(StringComparer.Ordinal);

        public List<string> LeftBehind { get; } = [];

        public List<string> Lines { get; } = [];

        /// <summary>Every new row is cut off once, after it was made and before the ledger knew.</summary>
        public bool CutOffOnce { get; set; }

        public int Generation { get; set; } = 1;

        public Guid ActorUserId => actor;

        public async Task<Guid> EnsureAsync(string key, Func<Guid, CancellationToken, Task<bool>> exists,
            Func<Guid, CancellationToken, Task<Guid>> create, CancellationToken ct)
        {
            if (Made.TryGetValue(key, out var made) && await exists(made, ct))
                return made;
            var resumed = _planned.TryGetValue(key, out var planned);
            if (!resumed)
                _planned[key] = planned = Guid.NewGuid();
            var id = await create(planned, ct);
            if (CutOffOnce && !resumed)
                throw new IOException("The run was cut off");
            _planned.Remove(key);
            return Made[key] = id;
        }

        public Task<IReadOnlyDictionary<string, Guid>> MadeAsync(string keyPrefix, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, Guid>>(Made
                .Where(p => p.Key.StartsWith(keyPrefix, StringComparison.Ordinal) && !LeftBehind.Contains(p.Key))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal));

        public Task MarkRetiredAsync(string key, CancellationToken ct)
        {
            Made.Remove(key);
            return Task.CompletedTask;
        }

        public Task MarkLeftBehindAsync(string key, string reason, CancellationToken ct)
        {
            LeftBehind.Add(key);
            return Task.CompletedTask;
        }

        public void Report(string line) => Lines.Add(line);
    }
}
