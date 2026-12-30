using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Notifications.Contracts;
using Humans.Roles.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Humans.Users.Contracts;
using Humans.Users.Data;

namespace Humans.Camps.Tests.Infrastructure;

/// <summary>
/// Base class for service tests. It does not pre-build the service under test: each test class
/// constructs its own from these resources.
/// </summary>
public abstract class CampsTestHarness : IDisposable
{
    private static readonly System.Reflection.PropertyInfo LegacyDisplayNameProperty =
        typeof(User).GetProperty("DisplayName")
        ?? throw new InvalidOperationException("User.DisplayName property missing.");

    private protected DbContextOptions<UsersDbContext> DbOptions { get; }
    private protected UsersDbContext Db { get; }
    private readonly SectionTestDbs _dbs = new();

    private readonly Lazy<SectionTestDb<CampsDbContext>> _campsDb;
    private protected CampsDbContext CampsDb => _campsDb.Value.Context;
    private protected TestDbContextFactory<CampsDbContext> CampsDbFactory => _campsDb.Value.Factory;

    private protected FakeClock Clock { get; }
    private protected IMemoryCache Cache { get; } = new MemoryCache(new MemoryCacheOptions());

    // xUnit builds a fresh class instance per test, so these substitutes never leak state.

    private protected IAuditLogService AuditLog { get; } = Substitute.For<IAuditLogService>();
    private protected INotificationEmitter Notifier { get; } = Substitute.For<INotificationEmitter>();
    private protected FakeRoles Roles { get; } = new();
    private protected Humans.Teams.Contracts.ISystemTeamSync TeamSync { get; } = Substitute.For<Humans.Teams.Contracts.ISystemTeamSync>();
    private protected FakeCurrentUserContext Caller { get; } = new();
    private protected ISystemRoleService SystemRoles { get; } = Substitute.For<ISystemRoleService>();
    private protected ICampService CampReads { get; } = Substitute.For<ICampService>();

    private protected Humans.Permissions.Contracts.IPermissionService Permissions { get; } =
        Substitute.For<Humans.Permissions.Contracts.IPermissionService>();
    /// <summary>Callers are Camps admins unless a test says otherwise. Free Camping is separately granted.</summary>
    private protected CampCaller CampCaller => new(Caller, SystemRoles, Permissions);

    private protected CampLeads LeadsOver(ICampRepository repo) => new(repo, Roles, Roles, Roles);

    private protected CampSeasonRoles SeasonRolesOver(ICampRepository repo) =>
        new(repo, LeadsOver(repo), Roles, Roles, NullLogger<CampSeasonRoles>.Instance);

    /// <summary>The caching service over <paramref name="inner"/>, reaching leads as the app does.</summary>
    private protected CachingCampService CacheOver(ICampManagement inner, Action<IServiceCollection>? register = null)
    {
        var services = new ServiceCollection();
        services.AddKeyedScoped(CachingCampService.InnerServiceKey, (_, _) => inner);
        services.AddScoped(_ => LeadsOver(new CampRepository(CampsDbFactory)));
        services.AddScoped(_ => SeasonRolesOver(new CampRepository(CampsDbFactory)));
        services.AddScoped(_ => CampCaller);
        services.AddScoped(_ => TeamSync);
        register?.Invoke(services);
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return new CachingCampService(
            provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<CachingCampService>.Instance, new KeyLocalizer());
    }

    private readonly List<ServiceProvider> _providers = [];

    private sealed class KeyLocalizer : IStringLocalizer<CampsResource>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] => new(name, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private protected Task LeadAsync(Guid campId, Guid userId) =>
        Roles.SeedCoordinatorsAsync(CampOwner.Of(campId), [userId]);

    /// <summary>Puts the person in the season's role of that name.</summary>
    private protected async Task HoldSeasonRoleAsync(Guid seasonId, string name, Guid userId)
    {
        var owner = CampSeasonOwner.Of(seasonId);
        var role = (await Roles.GetRolesAsync()).FirstOrDefault(r => r.Owner == owner && string.Equals(r.Name, name, StringComparison.Ordinal))
            ?? (await Roles.CreateAsync(owner, new RoleInput(
                name, null, null, 2, [], 0, RolePeriod.YearRound, null, IsPublic: true, IsCoordinator: false, []))).Role!;
        await Roles.AssignAsync(role.Id, userId);
    }

    private protected async Task<IReadOnlyList<Guid>> LeadIdsAsync(Guid campId) =>
        [.. (await LeadsOver(new CampRepository(CampsDbFactory)).ListAsync()).Where(l => l.CampId == campId).Select(l => l.UserId)];

    protected CampsTestHarness(Instant? now = null)
    {
        DbOptions = TestDbOptions.InMemory<UsersDbContext>();
        Db = new UsersDbContext(DbOptions);
        _dbs.Track(Db);

        _campsDb = _dbs.Add<CampsDbContext>(o => new(o));
        Clock = new FakeClock(now ?? Instant.FromUtc(2026, 3, 1, 12, 0));
        SystemRoles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        // Camp.Manage as the permission engine answers it: Admin and Camps Admin on every camp, a lead on their camp.
        Permissions.HasAsync(CampsPermissions.Manage, Arg.Any<Humans.Base.Authorization.Owner>(), Arg.Any<CancellationToken>())
            .Returns(async call => Caller.UserId is { } id
                && (await SystemRoles.IsUserAdminAsync(id)
                    || await SystemRoles.HasActiveRoleAsync(id, CampsRoles.CampsAdmin)
                    || (await CampReads.GetCampByIdAsync(call.Arg<Humans.Base.Authorization.Owner>().Id))?.IsLead(id) == true));
    }

    /// <summary>
    /// Flushes <see cref="Db"/> and every touched section context, so a test seeding across
    /// several need not track which context each row landed in.
    /// </summary>
    private protected Task SaveAllAsync(CancellationToken ct = default) => _dbs.SaveAllAsync(ct);

    /// <summary>
    /// Clears the change tracker on <see cref="Db"/> and every peeled-section
    /// context. Tests do this after exercising a service so the read-back sees
    /// what the repository actually wrote rather than the instance the seed
    /// left tracked — the entity lives in whichever context owns its
    /// section, so clearing only <see cref="Db"/> silently returns stale state.
    /// </summary>
    private protected void ClearAllTrackers() => _dbs.ClearTrackers();

    /// <summary>Synchronous <see cref="SaveAllAsync"/>.</summary>
    private protected void SaveAll() => _dbs.SaveAll();

    public virtual void Dispose()
    {
        Cache.Dispose();
        foreach (var provider in _providers) provider.Dispose();
        _dbs.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>An <see cref="IUserService"/> substitute whose readers read this harness's in-memory DB.</summary>
    private protected IUserService NewDbBackedUserService()
    {
        var svc = Substitute.For<IUserService>();

        svc.StubGetUserInfoFromContext(Db);
        svc.StubGetUserInfosFromDb(DbOptions);
        svc.StubAllUserInfosFromDb(DbOptions);

        return svc;
    }

    // Seeders add to Db without saving: callers stage several, then save once.

    protected User SeedUser(Guid? id = null, string displayName = "Test User")
    {
        var userId = id ?? Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            UserName = $"test-{userId}@test.com",
            Email = $"test-{userId}@test.com",
            PreferredLanguage = "en",
        };
        LegacyDisplayNameProperty.SetValue(user, displayName);
        Db.Users.Add(user);
        return user;
    }

    protected User SeedUser(string displayName) => SeedUser(null, displayName);

}
