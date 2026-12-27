using Humans.Users.Services;
using Humans.Auth.Data;
using Humans.Auth.Domain;
using AwesomeAssertions;
using Humans.Consent.Services;
using Humans.Audit.Services;
using Humans.Base.Constants;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Humans.Users.Contracts;
using Humans.Users.Data;

namespace Humans.Integration.Tests.AccountMerge;

/// <summary>
/// Per-user reads on AuditLog and Consent surface the merged source's rows through
/// <c>UserInfo.MergedUserIds</c>.
/// </summary>
public class ChainFollowReadTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    [HumansFact(Timeout = 30_000)]
    public async Task AuditLog_ReadByUserId_FollowsMergeChain()
    {
        var description = $"chain-follow-audit-{Guid.NewGuid():N}";

        var (sourceId, targetId) = await Factory.SeedMergeFixtureAsync(b =>
        {
            b.WithSourceAuditLogEntry("AccountAnonymized", description);
        });
        var requestId = await Factory.SeedMergeRequestAsync(sourceId, targetId);

        var adminId = await SeedAdminUserAsync();
        await MergeRequestedPairAsync(requestId, adminId);

        await using var assertScope = Factory.Services.CreateAsyncScope();
        var auditReader = assertScope.ServiceProvider.GetRequiredService<IAuditLogReader>();
        var entries = await auditReader.GetByUserAsync(targetId, count: 100);

        entries.Should().Contain(
            e => e.Description == description
                 && e.SubjectType == "User"
                 && e.SubjectId == sourceId,
            "chain-follow surfaces the source-attributed audit entry under target reads");
    }

    [HumansFact(Timeout = 30_000)]
    public async Task ConsentRecords_ReadByUserId_FollowsMergeChain()
    {
        Guid versionId;

        var (sourceId, targetId) = await Factory.SeedMergeFixtureAsync();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var builder = new MergeFixtureBuilder(scope, sourceId, targetId);
            versionId = builder.SeedDocumentVersionNow($"ChainFollowDoc-{Guid.NewGuid():N}"[..24]);
            builder.WithSourceConsentRecord(versionId);
            await builder.SaveAllAsync();
        }

        var requestId = await Factory.SeedMergeRequestAsync(sourceId, targetId);

        var adminId = await SeedAdminUserAsync();
        await MergeRequestedPairAsync(requestId, adminId);

        // Only the source consented to this version, so a match under a target read proves the union.
        await using var assertScope = Factory.Services.CreateAsyncScope();
        var consentService = assertScope.ServiceProvider.GetRequiredService<IConsentManagement>();
        var dashboard = await consentService.GetConsentDashboardAsync(targetId);

        dashboard.History.Should().Contain(
            h => h.DocumentVersionId == versionId,
            "chain-follow surfaces the source-attributed consent record under target reads");
    }

    private async Task<Guid> SeedAdminUserAsync()
    {
        // An admin user with an active Admin role: the merge FKs the request and audit row to it, and team folds
        // need an actor allowed to remove members.
        await using var scope = Factory.Services.CreateAsyncScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var authDb = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var now = SystemClock.Instance.GetCurrentInstant();

        var adminId = Guid.NewGuid();
        var admin = new User
        {
            Id = adminId,
            DisplayName = "Test Admin",
            Email = $"admin-{adminId:N}@example.test",
            UserName = $"admin-{adminId:N}@example.test",
            CreatedAt = now,
        };
        var result = await um.CreateAsync(admin);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to seed admin user for ChainFollowReadTests: "
                + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        authDb.SystemRoles.Add(new SystemRole
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            RoleName = RoleNames.Admin,
            ValidFrom = now.Minus(Duration.FromDays(1)),
            ValidTo = null,
            CreatedAt = now,
            CreatedByUserId = adminId,
        });
        await authDb.SaveChangesAsync();
        return adminId;
    }

    private async Task MergeRequestedPairAsync(Guid requestId, Guid adminUserId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        ActAs(scope.ServiceProvider, adminUserId);
        // The self-service shape: the account that asked is kept and its pending address confirmed.
        var request = await scope.ServiceProvider.GetRequiredService<UsersDbContext>().AccountMergeRequests
            .AsNoTracking().SingleAsync(r => r.Id == requestId);
        await scope.ServiceProvider.GetRequiredService<IAccountMergeService>().MergeAsync(
            request.TargetUserId, request.SourceUserId, adminUserId,
            pendingEmailIdToVerify: request.PendingEmailId);
    }
}
