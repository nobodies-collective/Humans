using System.Reflection;
using AwesomeAssertions;
using Humans.Base.Data;
using Humans.Base.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>
/// What another group's deployment does: a database left on an old version, with nothing moved by hand, starts on
/// today's code. The old version is every section's migrations up to a date; the start is the real app host.
/// </summary>
public sealed class UpgradeFromOldVersionTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bo = Guid.NewGuid();
    private static readonly Guid MergedIntoAna = Guid.NewGuid();
    private static readonly Guid Erased = Guid.NewGuid();
    private static readonly Guid Borrower = Guid.NewGuid();
    private static readonly Guid AnaProfile = Guid.NewGuid();
    private static readonly Guid Kitchen = Guid.NewGuid();
    private static readonly Guid Closed = Guid.NewGuid();
    private static readonly Guid Lead = Guid.NewGuid();
    private static readonly Guid Cook = Guid.NewGuid();
    private static readonly Guid CookTwin = Guid.NewGuid();
    private static readonly Guid ClosedRole = Guid.NewGuid();
    private static readonly Guid BudgetYear = Guid.NewGuid();
    private static readonly Guid BudgetChange = Guid.NewGuid();
    private static readonly Guid Burn = Guid.NewGuid();
    private static readonly Guid YearRow = Guid.NewGuid();

    private const string EmptyJson = "{}";

    private readonly HumansTestDatabase _database = database;
    private string _connectionString = string.Empty;

    /// <summary>The oldest chains in the code, and the last ones from before the old places began to be dropped.</summary>
    [HumansTheory(Timeout = 300000)]
    [InlineData("20260813", "profiles")]
    [InlineData("20261218", "user_profiles")]
    public async Task Start_OldDatabaseWithNothingMoved_KeepsTheData(string version, string profiles)
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"upgrade_{version}";
        _connectionString = await _database.CreateEmptyDatabaseAsync(name, ct);
        await MigrateToAsync(version, ct);
        await SeedAsync(profiles);
        // Settings has the events only on the newer version; the copy that filled it there is long gone.
        var hasEvents = await ScalarAsync("SELECT to_regclass('public.settings_events')::text") is not null;
        if (hasEvents) await SeedYearRowsAsync();

        await using (var upgraded = new HumansWebApplicationFactory(_connectionString))
        {
            await upgraded.InitializeAsync();
            (await upgraded.CreateClient().GetAsync("/api/version", ct)).EnsureSuccessStatusCode();
        }

        await AssertEmailsAsync();
        (await ScalarAsync($"""SELECT "ProfilePictureStorageKey" FROM user_profiles WHERE "UserId" = '{Ana}'"""))
            .Should().Be($"uploads/profile-pictures/{AnaProfile}.png", "the file is still named by the profile's id");
        await AssertRolesAsync();
        if (hasEvents) await AssertYearRowsAsync();
        (await ScalarAsync($"""
            SELECT "Action" || '|' || "SubjectType" || '|' || "Description" || '|' || "ActorUserId" || '|' || "TargetId"
            FROM audit_log_temporary_entries WHERE "Id" = '{BudgetChange}'
            """)).Should().Be($"BudgetChanged|BudgetYear|Raised the budget|{Bo}|{BudgetYear}");
        (await ScalarAsync("SELECT to_regclass('public.budget_audit_logs')::text")).Should().BeNull();

        await _database.DropDatabaseAsync(name, CancellationToken.None);
    }

    /// <summary>One row per section that filed by year, with no event.</summary>
    private async Task SeedYearRowsAsync()
    {
        await InsertAsync("settings_events", $"""
            "Id" = '{Burn}', "EventName" = 'Burn', "Year" = 2026, "TimeZoneId" = 'Europe/Madrid',
            "GateOpeningDate" = '2026-07-07', "Status" = 'Active', "EarlyEntryCapacity" = '{EmptyJson}'
            """);
        await InsertAsync("camps", $""" "Id" = '{YearRow}', "Slug" = 'old-barrio' """);
        await InsertAsync("containers", $""" "Id" = '{YearRow}', "Name" = 'Old box' """);
        await InsertAsync("camp_seasons", $"""
            "Id" = '{YearRow}', "CampId" = '{YearRow}', "Year" = 2026, "Name" = 'Old barrio', "Status" = 'Active',
            "AcceptingMembers" = 'Yes', "KidsWelcome" = 'Yes', "KidsVisiting" = 'Yes', "HasPerformanceSpace" = 'No',
            "AdultPlayspace" = 'No'
            """);
        await InsertAsync("container_placements", $""" "ContainerId" = '{YearRow}', "Year" = 2026 """);
        await InsertAsync("city_settings", $""" "Id" = '{YearRow}', "Year" = 2026 """);
        await InsertAsync("store_products", $""" "Id" = '{YearRow}', "Year" = 2026, "Name" = 'Ice' """);
        await InsertAsync("ticket_event_participations", $"""
            "Id" = '{YearRow}', "UserId" = '{Ana}', "Year" = 2026, "Status" = 'Attended', "Source" = 'TicketSync'
            """);
        await InsertAsync("rideshare_settings", $""" "Id" = '{YearRow}', "Year" = 2026 """);
        await InsertAsync("grant_programs", $"""
            "Id" = '{YearRow}', "Year" = 2026, "Name" = 'Old grant', "Status" = 'Closed'
            """);
        await InsertCampHolderAsync("Head of camp", "Lead", Ana);
        await InsertCampHolderAsync("Leave No Trace", "None", Bo);
    }

    private async Task InsertCampHolderAsync(string role, string specialRole, Guid user)
    {
        var id = Guid.NewGuid();
        await InsertAsync("camp_role_definitions", $"""
            "Id" = '{id}', "Name" = '{role}', "Slug" = '{specialRole.ToLowerInvariant()}', "SlotCount" = 1, "SpecialRole" = '{specialRole}'
            """);
        await InsertAsync("camp_members", $"""
            "Id" = '{id}', "CampSeasonId" = '{YearRow}', "UserId" = '{user}', "Status" = 'Active'
            """);
        await InsertAsync("camp_role_assignments", $"""
            "CampSeasonId" = '{YearRow}', "CampRoleDefinitionId" = '{id}', "CampMemberId" = '{id}'
            """);
    }

    private async Task AssertYearRowsAsync()
    {
        foreach (var (table, key) in new[]
        {
            ("camp_seasons", "Id"), ("container_placements", "ContainerId"), ("city_settings", "Id"),
            ("store_products", "Id"), ("ticket_event_participations", "Id"), ("rideshare_settings", "Id"),
            ("grant_programs", "Id"),
        })
        {
            (await ScalarAsync($"""SELECT "EventSettingsId"::text FROM {table} WHERE "{key}" = '{YearRow}'"""))
                .Should().Be(Burn.ToString(), $"{table} is filed under its year's event");
        }

        (await ScalarAsync($"""
            SELECT string_agg(r."OwnerKind" || '|' || r."Name" || '|' || a."UserId", ',' ORDER BY r."OwnerKind")
            FROM role_definitions r JOIN role_assignments a ON a."RoleId" = r."Id" WHERE r."OwnerId" = '{YearRow}'
            """)).Should().Be($"Camp|Camp Lead|{Ana},CampSeason|Leave No Trace|{Bo}");
    }

    private async Task AssertEmailsAsync()
    {
        (await ScalarAsync($"""
            SELECT string_agg("Email" || '|' || "IsVerified" || '|' || "IsNotificationTarget", ',')
            FROM user_emails WHERE "UserId" = '{Ana}'
            """)).Should().Be("Ana@example.org|true|true");
        (await ScalarAsync($"""SELECT string_agg("Email", ',') FROM user_emails WHERE "UserId" = '{Bo}'"""))
            .Should().Be("bo@example.org", "an address its owner removed stays removed");
        (await ScalarAsync($"""SELECT count(*)::text FROM user_emails WHERE "UserId" IN ('{Borrower}', '{Erased}')"""))
            .Should().Be("0", "one address is confirmed on Bo's account, the other belongs to an erased one");
        (await ScalarAsync("""
            SELECT count(*)::text FROM information_schema.columns
            WHERE table_name = 'users' AND column_name IN ('Email', 'NormalizedEmail', 'EmailConfirmed')
            """)).Should().Be("0");
    }

    private async Task AssertRolesAsync()
    {
        (await ScalarAsync($"""
            SELECT string_agg("Name" || '|' || "Slug" || '|' || "SlotCount" || '|' || "Priorities" || '|' || "IsCoordinator",
                ',' ORDER BY "SortOrder")
            FROM role_definitions WHERE "OwnerKind" = 'Team' AND "OwnerId" = '{Kitchen}' AND "Id" <> '{CookTwin}'
            """)).Should().Be("Lead|lead|1|Critical|true,Cook!|cook|2|None,None|false".Replace("Cook!|cook", CookSlug(), StringComparison.Ordinal));
        (await ScalarAsync($"""SELECT count(DISTINCT "Slug")::text FROM role_definitions WHERE "OwnerId" = '{Kitchen}'"""))
            .Should().Be("3");
        (await ScalarAsync($"""
            SELECT string_agg("RoleId" || '|' || "UserId" || '|' || "Slot", ',' ORDER BY "RoleId" = '{Cook}')
            FROM role_assignments WHERE "RoleId" IN ('{Lead}', '{Cook}', '{CookTwin}')
            """)).Should().Be($"{Lead}|{Ana}|0,{Cook}|{Ana}|1", "a merged holder is the survivor; erased and former ones go");
        (await ScalarAsync($"""
            SELECT string_agg("Action", ',' ORDER BY "Action") FROM audit_log_entries
            WHERE "JobName" = 'teams.remove-leftover-roles' AND "SubjectId" = '{ClosedRole}'
            """)).Should().Be("TeamRoleDefinitionDeleted,TeamRoleUnassigned", "a closed team owns no roles in Roles");
        (await ScalarAsync("SELECT to_regclass('public.team_role_definitions')::text")).Should().BeNull();
        (await ScalarAsync($"""
            SELECT count(*)::text FROM audit_log_entries
            WHERE "JobName" = 'teams.move-roles' AND "Action" IN ('RoleCreated', 'RoleHolderAdded')
            """)).Should().Be("5");
    }

    /// <summary>Of two names that give one link, the lower id keeps it, as Postgres orders them.</summary>
    private static string CookSlug() =>
        string.CompareOrdinal(Cook.ToString(), CookTwin.ToString()) < 0 ? "Cook!|cook" : $"Cook!|cook-{Cook.ToString()[..8]}";

    private async Task SeedAsync(string profiles)
    {
        await InsertUserAsync(Ana, "Ana@example.org");
        await InsertUserAsync(Bo, "bo-removed@example.org");
        await InsertUserAsync(MergedIntoAna, "merged@merged.local", "Merged", Ana);
        await InsertUserAsync(Erased, "erased@deleted.local", "Deleted");
        await InsertUserAsync(Borrower, "BO@example.org");
        await InsertAsync("user_emails", $"""
            "UserId" = '{Bo}', "Email" = 'bo@example.org', "IsVerified" = true, "IsNotificationTarget" = true
            """);
        await InsertAsync(profiles, $"""
            "Id" = '{AnaProfile}', "UserId" = '{Ana}', "ProfilePictureContentType" = 'image/png'
            """);

        await InsertTeamAsync(Kitchen, "Kitchen", isActive: true);
        await InsertTeamAsync(Closed, "Closed", isActive: false);
        await InsertRoleAsync(Lead, Kitchen, "Lead", 1, "Critical", isManagement: true);
        await InsertRoleAsync(Cook, Kitchen, "Cook!", 2, "", isManagement: false);
        await InsertRoleAsync(CookTwin, Kitchen, "Cook?", 1, "None", isManagement: false);
        await InsertRoleAsync(ClosedRole, Closed, "Lead", 1, "None", isManagement: true);
        await InsertHolderAsync(Kitchen, Lead, MergedIntoAna, 0);
        await InsertHolderAsync(Kitchen, CookTwin, Bo, 0, left: true);
        await InsertHolderAsync(Kitchen, Cook, Erased, 0);
        await InsertHolderAsync(Kitchen, Cook, Ana, 1);
        await InsertHolderAsync(Closed, ClosedRole, Bo, 0);

        await InsertAsync("budget_years", $"""
            "Id" = '{BudgetYear}', "Year" = '2026', "Name" = 'Budget 2026', "Status" = 'Active'
            """);
        await InsertAsync("budget_audit_logs", $"""
            "Id" = '{BudgetChange}', "BudgetYearId" = '{BudgetYear}', "EntityType" = 'BudgetYear',
            "EntityId" = '{BudgetYear}', "Description" = 'Raised the budget', "ActorUserId" = '{Bo}'
            """);
    }

    private Task InsertUserAsync(Guid id, string email, string state = "Active", Guid? mergedInto = null) =>
        InsertAsync("users", $"""
            "Id" = '{id}', "Email" = '{email}', "State" = '{state}',
            "UserName" = '{id}', "NormalizedUserName" = '{id}',
            "MergedToUserId" = {(mergedInto is null ? "NULL" : $"'{mergedInto}'")}
            """);

    private Task InsertTeamAsync(Guid id, string name, bool isActive) => InsertAsync("teams", $"""
        "Id" = '{id}', "Name" = '{name}', "Slug" = '{id}', "IsActive" = {isActive}, "SystemTeamType" = 'None'
        """);

    private Task InsertRoleAsync(Guid id, Guid team, string name, int slots, string priorities, bool isManagement) =>
        InsertAsync("team_role_definitions", $"""
            "Id" = '{id}', "TeamId" = '{team}', "Name" = '{name}', "SlotCount" = {slots}, "Priorities" = '{priorities}',
            "SortOrder" = {slots}, "Period" = 'YearRound', "IsManagement" = {isManagement}
            """);

    private async Task InsertHolderAsync(Guid team, Guid role, Guid user, int slot, bool left = false)
    {
        var member = Guid.NewGuid();
        var existing = await ScalarAsync(
            $"""SELECT "Id"::text FROM team_members WHERE "TeamId" = '{team}' AND "UserId" = '{user}'""");
        if (existing is null)
        {
            await InsertAsync("team_members", $"""
                "Id" = '{member}', "TeamId" = '{team}', "UserId" = '{user}', "Role" = 'Member',
                "LeftAt" = {(left ? "now()" : "NULL")}
                """);
        }

        await InsertAsync("team_role_assignments", $"""
            "TeamRoleDefinitionId" = '{role}', "TeamMemberId" = '{existing ?? member.ToString()}', "SlotIndex" = {slot}
            """);
    }

    /// <summary>
    /// One row with <paramref name="values"/>, written as <c>"Column" = value</c> pairs. Other required columns, which
    /// differ from version to version, get an empty value of their type.
    /// </summary>
    private async Task InsertAsync(string table, string values)
    {
        await ExecuteAsync($"""
            DO $$
            DECLARE filler text;
            BEGIN
                CREATE TEMP TABLE new_row (LIKE {table} INCLUDING DEFAULTS) ON COMMIT DROP;
                SELECT string_agg(format('ALTER TABLE new_row ALTER COLUMN %I SET DEFAULT %s', column_name,
                    CASE data_type
                        WHEN 'boolean' THEN 'false'
                        WHEN 'uuid' THEN 'gen_random_uuid()'
                        WHEN 'timestamp with time zone' THEN 'now()'
                        WHEN 'jsonb' THEN '''[]'''
                        WHEN 'integer' THEN '0'
                        WHEN 'numeric' THEN '0'
                        WHEN 'double precision' THEN '0'
                        WHEN 'date' THEN 'current_date'
                        ELSE '''''' END), ';')
                INTO filler
                FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = '{table}' AND is_nullable = 'NO' AND column_default IS NULL;
                EXECUTE filler;
                INSERT INTO new_row DEFAULT VALUES;
                UPDATE new_row SET {values};
                INSERT INTO {table} SELECT * FROM new_row;
            END $$
            """);
    }

    /// <summary>Applies each section's migrations up to and including the day <paramref name="version"/> names.</summary>
    private async Task MigrateToAsync(string version, CancellationToken ct)
    {
        var sections = Factory.RegisteredServices
            .Select(service => service.ImplementationInstance)
            .OfType<SectionDbContextRegistration>();
        foreach (var section in sections)
        {
            await using var context = (DbContext)CreateContextMethod
                .MakeGenericMethod(section.ContextType).Invoke(null, [_connectionString])!;
            var later = context.Database.GetMigrations()
                .Where(migration => string.CompareOrdinal(migration[..8], version) > 0)
                .ToHashSet(StringComparer.Ordinal);
            await SectionMigrationRunner.MigrateAsync(
                context, section.SentinelTable, NullLogger.Instance, _ => Task.CompletedTask, ct, later);
        }
    }

    private static readonly MethodInfo CreateContextMethod = typeof(UpgradeFromOldVersionTests)
        .GetMethod(nameof(CreateContext), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static TContext CreateContext<TContext>(string connectionString)
        where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.UseNodaTime();
                npgsql.MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
                npgsql.MigrationsHistoryTable(SectionMigrationsHistory.TableFor<TContext>());
            })
            .Options;
        return (TContext)Activator.CreateInstance(typeof(TContext), options)!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) as string;
    }
}
