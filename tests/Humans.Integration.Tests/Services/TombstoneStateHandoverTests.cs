using AwesomeAssertions;
using Humans.Base.Hosting;
using Humans.Integration.Tests.Infrastructure;
using Humans.Users.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>
/// The tombstone-state handover against the real tables, the way start-up runs it on a deployment that never pressed
/// the button: users still has its old email columns, start-up stores the states and only then drops them.
/// </summary>
public class TombstoneStateHandoverTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string BeforeDrop = "20261227130149_DropPeopleAdminNotes";

    [HumansFact(Timeout = 180000)]
    public async Task Startup_ColumnTombstones_StoresTheirStateBeforeDrop()
    {
        await RevertDropAsync();
        var erased = await SeedUserAsync("someone@deleted.local");
        var merged = await SeedUserAsync("merged@example.org", mergedAt: "now()");
        var purged = await SeedUserAsync("someone@purged.local");
        var live = await SeedUserAsync("live@example.org");

        await RestartAsync();

        (await StateAsync(erased)).Should().Be("Deleted");
        (await StateAsync(merged)).Should().Be("Merged");
        (await StateAsync(purged)).Should().Be("Deleted");
        (await StateAsync(live)).Should().Be("Active");
        (await ScalarAsync($"""SELECT "Description" FROM audit_log_entries WHERE "Action" = 'TombstoneStateRecorded' AND "SubjectId" = '{erased}'"""))
            .Should().Be("State Active stored as Deleted, the tombstone its columns held");
        (await ScalarAsync("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_name = 'users' AND column_name IN ('Email', 'NormalizedEmail', 'EmailConfirmed')
            """)).Should().Be("0");
    }

    /// <summary>Takes Users back to the migration before the drop: the shape an older deployment still has.</summary>
    private async Task RevertDropAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        await db.GetService<IMigrator>().MigrateAsync(BeforeDrop, TestContext.Current.CancellationToken);
    }

    /// <summary>Runs start-up's database step again on the same database: migrations, held drops and handovers.</summary>
    private Task RestartAsync() => Factory.Services.GetServices<IHostedService>()
        .OfType<DatabaseMigrationHostedService>()
        .Single()
        .StartingAsync(TestContext.Current.CancellationToken);

    private async Task<Guid> SeedUserAsync(string email, string mergedAt = "NULL")
    {
        var id = Guid.NewGuid();
        await ScalarAsync($"""
            INSERT INTO users ("Id", "DisplayName", "State", "UserName", "Email", "MergedAt", "CreatedAt", "PreferredLanguage",
                "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('{id}', '', 'Active', '{id}', '{email}', {mergedAt}, now(), 'en', false, false, false, false, 0)
            """);
        return id;
    }

    private Task<string?> StateAsync(Guid id) =>
        ScalarAsync($"""SELECT "State" FROM users WHERE "Id" = '{id}'""");

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var command = Factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        return (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))?.ToString();
    }
}
