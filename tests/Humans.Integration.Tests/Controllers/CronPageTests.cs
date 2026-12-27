using System.Net;
using AwesomeAssertions;
using Humans.Agent.Data;
using Humans.Agent.Domain;
using Humans.AuditLog.Data;
using Humans.Cron;
using Humans.Cron.Data;
using Humans.Cron.Domain;
using Humans.Cron.Services;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

/// <summary>Jobs started from <c>/Cron</c>, the way an Admin does it, on real rows.</summary>
public sealed class CronPageTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private static readonly Instant Now = SystemClock.Instance.GetCurrentInstant();

    [HumansFact(Timeout = 60000)]
    public async Task RunNow_Admin_PrunesOldRuns()
    {
        await AddRunsAsync(daysAgo: [91, 89]);
        var adminId = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        var run = await RunNowAsync("cron-runs-prune");

        run.Result.Should().Be(CronRunResult.Succeeded);
        (await RunsAsync()).Where(r => r.Id != run.Id).Should().ContainSingle("run records are kept for 90 days")
            .Which.StartedAt.Should().BeGreaterThan(Now - Duration.FromDays(90));
        using var scope = Factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AuditLogDbContext>().AuditLogEntries
                .SingleAsync(a => a.Action == CronAuditActions.CronJobRunByHand.Name))
            .ActorUserId.Should().Be(adminId, "a run started by hand names who started it");
    }

    [HumansFact(Timeout = 60000)]
    public async Task ConversationRetention_LastMessageTooOld_DeletesConversation()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
        await Client.PostFormAsync("/Cron", "/Agent/Admin/Settings", ("Enabled", "true"), ("DailyMessageCap", "30"),
            ("HourlyMessageCap", "10"), ("DailyTokenCap", "50000"), ("RetentionDays", "30"));
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
            db.AgentConversations.AddRange(Conversation("quiet", lastMessageDaysAgo: 31), Conversation("active", lastMessageDaysAgo: 29));
            await db.SaveChangesAsync();
        }

        await RunNowAsync("agent-conversation-retention");

        using var after = Factory.Services.CreateScope();
        (await after.ServiceProvider.GetRequiredService<AgentDbContext>().AgentMessages.Select(m => m.Content).ToListAsync())
            .Should().Equal(["active"], "what counts is the last message and the period an Admin set (Agent-9)");
    }

    private static AgentConversation Conversation(string message, int lastMessageDaysAgo) => new()
    {
        Id = Guid.NewGuid(),
        UserId = Guid.NewGuid(),
        StartedAt = Now - Duration.FromDays(100),
        LastMessageAt = Now - Duration.FromDays(lastMessageDaysAgo),
        MessageCount = 1,
        Messages = [new AgentMessage { Id = Guid.NewGuid(), Content = message, CreatedAt = Now - Duration.FromDays(100) }],
    };

    /// <summary>Presses "Run now" and waits for the run to end.</summary>
    private async Task<CronRun> RunNowAsync(string jobId)
    {
        using var response = await Client.PostFormAsync("/Cron", $"/Cron/{jobId}/RunNow");
        response.StatusCode.Should().Be(HttpStatusCode.Found);
        await Factory.Services.GetRequiredService<CronRunner>().WaitForRunsAsync(CancellationToken.None);
        return (await RunsAsync()).Single(r => r.Trigger == CronRunTrigger.RunNow);
    }

    private async Task AddRunsAsync(int[] daysAgo)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CronDbContext>();
        db.CronRuns.AddRange(daysAgo.Select(days => new CronRun
        {
            Id = Guid.NewGuid(),
            JobId = "cron-runs-prune",
            Trigger = CronRunTrigger.Schedule,
            Result = CronRunResult.Succeeded,
            StartedAt = Now - Duration.FromDays(days),
            FinishedAt = Now - Duration.FromDays(days),
        }));
        await db.SaveChangesAsync();
    }

    private async Task<List<CronRun>> RunsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CronDbContext>().CronRuns.AsNoTracking().ToListAsync();
    }
}
