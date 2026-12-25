using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Integration.Tests.Infrastructure;
using Humans.Users.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Humans.Integration.Tests.Gdpr;

public class ErasureTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    [HumansFact(Timeout = 300000)]
    public async Task Deletion_DueAccount_LeavesNothingUndeclared()
    {
        var subjectId = Guid.NewGuid();
        var planter = new PersonRowPlanter(subjectId);
        await planter.PlantAsync(Factory.Services);
        var before = await TracesAsync(planter);
        await File.WriteAllTextAsync("/tmp/claude-1000/-home-peter--t3-worktrees-Humans-holiday-tests-people-dd6a6f9a798fdf32/f0b26052-0b71-4725-9105-0a59edb54e71/scratchpad/before.txt", string.Join('\n', before.Ids) + "\n\n" + string.Join('\n', before.Texts));

        before.Texts.Should().NotBeEmpty();
        await using var host = Factory.WithWebHostBuilder(_ => { });
        using (var scope = host.Services.CreateScope())
        {
            using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter(nameof(ProcessAccountDeletionsJob));
            await scope.ServiceProvider.GetRequiredService<ProcessAccountDeletionsJob>().ExecuteAsync();
        }

        var after = await TracesAsync(planter);
        await File.WriteAllTextAsync("/tmp/claude-1000/-home-peter--t3-worktrees-Humans-holiday-tests-people-dd6a6f9a798fdf32/f0b26052-0b71-4725-9105-0a59edb54e71/scratchpad/after.txt", string.Join('\n', after.Ids) + "\n\n" + string.Join('\n', after.Texts));
        after.Ids.Should().BeEmpty();
    }

    private async Task<PersonTraces> TracesAsync(PersonRowPlanter planter)
    {
        await using var connection = await Factory.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        return await planter.FindTracesAsync(connection);
    }
}
