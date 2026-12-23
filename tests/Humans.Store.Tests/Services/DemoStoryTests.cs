using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Camps.Contracts;
using Humans.Holded.Contracts;
using Humans.Permissions.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using Humans.Store.Services;
using Humans.Store.Services.Demo;
using Humans.Stripe.Contracts;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Store.Tests.Services;

public sealed class DemoStoryTests
{
    private readonly TestDbContextFactory<StoreDbContext> _factory = new(TestDbOptions.InMemory<StoreDbContext>());
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ICampService _camps = Substitute.For<ICampService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly IHoldedService _holded = Substitute.For<IHoldedService>();
    private readonly IStripeService _stripe = Substitute.For<IStripeService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly FakeCurrentUserContext _current = new();
    private readonly EventSettingsInfo _event = BurnFixtures.Burn(year: 2026);
    private readonly Guid _actor = Guid.NewGuid();
    private readonly Dictionary<string, Guid> _crowd = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _madeCamps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _made = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _planned = new(StringComparer.Ordinal);
    private readonly CatalogService _catalog;
    private readonly Service _orders;
    private readonly StoreDemoStory _story;

    public DemoStoryTests()
    {
        var clock = new FakeClock(Instant.FromUtc(2026, 3, 14, 12, 0));
        _settings.GetActiveEventSettings().Returns(_event);
        _settings.GetAllEventSettingsAsync(Arg.Any<CancellationToken>()).Returns([_event]);
        _users.GetUserInfoAsync(_actor, Arg.Any<CancellationToken>()).Returns(UserFixtures.MakeUserInfo(_actor));
        _roles.IsUserAdminAsync(_actor, Arg.Any<CancellationToken>()).Returns(true);
        foreach (var (slug, number) in new[] { ("ember", 11), ("moon", 12) })
        {
            var lead = Guid.NewGuid();
            _crowd[DemoCast.HumanKey(number)] = lead;
            _users.GetUserInfoAsync(lead, Arg.Any<CancellationToken>()).Returns(new ValueTask<UserInfo?>(
                UserFixtures.MakeUserInfo(lead) with { IsFake = true }));
            var campId = Guid.NewGuid();
            var season = new CampSeasonInfo(Guid.NewGuid(), campId, _event.Year, null, slug, "", "en", [],
                default, default, default, default, 1, null, null, null, 0, null, null)
            { EventSettingsId = _event.Id, LeadUserIds = [lead] };
            var camp = new CampInfo(campId, slug, "demo@localhost", "", false, 0, [season]);
            _madeCamps[$"camps:camp:{_event.Id:N}:{slug}"] = campId;
            _camps.GetCampByIdAsync(campId, Arg.Any<CancellationToken>()).Returns(camp);
            _camps.GetCampSeasonByIdAsync(season.Id, Arg.Any<CancellationToken>()).Returns(season);
        }
        var permissions = Substitute.For<IPermissionService>();
        var caller = new StoreCaller(_current, _users, _roles, _camps, permissions, _settings, clock);
        var repository = new Repository(_factory);
        var storeEvents = new StoreEvents(_settings, clock);
        _catalog = new CatalogService(repository, _audit, clock, _holded, storeEvents, caller, NullLogger<CatalogService>.Instance);
        _orders = new Service(repository, _audit, Substitute.For<IAuditViewerService>(), _camps, Substitute.For<ITeamService>(),
            permissions, clock, _settings, _stripe, _catalog, storeEvents, caller, NullLogger<Service>.Instance);
        _story = new StoreDemoStory(_orders, _catalog, _settings, _camps, _users, _holded, _stripe, clock);
    }

    [HumansTheory]
    [Xunit.InlineData("product")]
    [Xunit.InlineData("order")]
    [Xunit.InlineData("line")]
    public async Task Tell_InterruptedLedger_PreservesOrderFixtures(string target)
    {
        var interrupted = false;
        var world = World(key =>
        {
            if (interrupted || !key.StartsWith($"store:{target}:", StringComparison.Ordinal)) return false;
            interrupted = true;
            return true;
        });
        await FluentActions.Awaiting(() => _story.TellAsync(world, CancellationToken.None)).Should().ThrowAsync<IOException>();
        await _story.TellAsync(world, CancellationToken.None);
        await _story.TellAsync(world, CancellationToken.None);
        await using var db = await _factory.CreateDbContextAsync();
        var product = await db.Products.AsNoTracking().SingleAsync();
        var orders = await db.Orders.AsNoTracking().Include(o => o.Lines).ToListAsync();
        orders.Should().HaveCount(2).And.OnlyContain(o => o.State == OrderState.Open && o.EventSettingsId == _event.Id);
        orders.SelectMany(o => o.Lines).Select(l => l.Qty).Should().BeEquivalentTo([2, 3]);
        orders.SelectMany(o => o.Lines).Should().OnlyContain(l => l.UnitPriceSnapshot == 12.50m && l.VatRateSnapshot == 21m
            && l.DepositAmountSnapshot == 5m && l.AddedByUserId == _actor);
        product.HoldedRevenueAccountNum.Should().BeNull();
        product.HoldedExpenseAccountNum.Should().BeNull();
        product.HoldedTransferAccountNum.Should().BeNull();
        (await db.Invoices.CountAsync()).Should().Be(0);
        (await db.Payments.CountAsync()).Should().Be(0);
        _made.Should().HaveCount(5);
        _audit.ReceivedCalls().Count(c => c.GetArguments().FirstOrDefault() is AuditActionDefinition action
            && action == StoreAuditActions.StoreOrderCreated).Should().Be(2);
        _audit.ReceivedCalls().Count(c => c.GetArguments().FirstOrDefault() is AuditActionDefinition action
            && action == StoreAuditActions.StoreLineAdded).Should().Be(2);
        _current.AsUser(_actor);
        var draft = (await _catalog.GetProductAsync(product.Id))!;
        (await _catalog.UpdateProductAsync(draft with { Name = "Tester title" })).Succeeded.Should().BeTrue();
        await _story.TellAsync(world, CancellationToken.None);
        (await _catalog.GetProductAsync(product.Id))!.Name.Should().Be("Tester title");
        (await _orders.GetOrderAsync(orders[0].Id))!.BalanceEur.Should().BeGreaterThan(0);

        (await _orders.RemoveLineAsync(orders[0].Id, orders[0].Lines.Single().Id)).Succeeded.Should().BeTrue();
        var retainedBalance = (await _orders.GetOrderAsync(orders[1].Id))!.BalanceEur;
        _current.AsUser(Guid.NewGuid());
        var unrelatedId = Guid.NewGuid();
        db.Orders.Add(new Order { Id = unrelatedId, CampSeasonId = Guid.NewGuid(), Year = _event.Year, EventSettingsId = _event.Id });
        await db.SaveChangesAsync();
        await _story.RetireAsync(world, CancellationToken.None);
        await _story.RetireAsync(world, CancellationToken.None);

        (await _catalog.GetProductAsync(product.Id))!.IsActive.Should().BeFalse();
        (await db.Orders.CountAsync()).Should().Be(2);
        (await db.OrderLines.CountAsync()).Should().Be(1);
        (await _orders.GetOrderAsync(orders[0].Id)).Should().BeNull();
        (await _orders.GetOrderAsync(orders[1].Id))!.BalanceEur.Should().Be(retainedBalance);
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == unrelatedId)).State.Should().Be(OrderState.Open);
        await world.Received().MarkLeftBehindAsync(Arg.Is<string>(key => key.StartsWith("store:order:", StringComparison.Ordinal)),
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [Xunit.InlineData(true, false)]
    [Xunit.InlineData(false, true)]
    public async Task Tell_ConfiguredIntegration_CreatesNothing(bool holded, bool checkout)
    {
        _holded.IsConfigured.Returns(holded);
        _stripe.IsStoreCheckoutConfigured.Returns(checkout);
        var world = World(_ => false);

        await _story.TellAsync(world, CancellationToken.None);

        await using var db = await _factory.CreateDbContextAsync();
        (await db.Products.CountAsync()).Should().Be(0);
        (await db.Orders.CountAsync()).Should().Be(0);
        world.Received(1).Report(Arg.Is<string>(line => line.Contains("configured", StringComparison.Ordinal)));
    }

    [HumansFact]
    public async Task Tell_NamedNonAdmin_CannotBorrowAmbientAdmin()
    {
        var ambient = Guid.NewGuid();
        _current.AsUser(ambient);
        _roles.IsUserAdminAsync(ambient, Arg.Any<CancellationToken>()).Returns(true);
        _roles.IsUserAdminAsync(_actor, Arg.Any<CancellationToken>()).Returns(false);

        await FluentActions.Awaiting(() => _story.TellAsync(World(_ => false), CancellationToken.None))
            .Should().ThrowAsync<AccessDeniedException>();

        await using var db = await _factory.CreateDbContextAsync();
        (await db.Products.CountAsync()).Should().Be(0);
    }

    private IDemoWorld World(Func<string, bool> interrupt)
    {
        var world = Substitute.For<IDemoWorld>();
        world.ActorUserId.Returns(_actor);
        world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var prefix = call.Arg<string>();
            IReadOnlyDictionary<string, Guid> rows = string.Equals(prefix, DemoCast.HumanKeyPrefix, StringComparison.Ordinal)
                ? _crowd : prefix.StartsWith("camps:", StringComparison.Ordinal) ? _madeCamps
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
}
