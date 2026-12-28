using Humans.Auth.Contracts;
using Humans.Base.Constants;
using Humans.Governance.Contracts;
using Humans.Consent.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Services.Dtos;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Governance.Services;

internal sealed class GovernanceIndexService(
    IGovernanceManagement applicationDecisionService,
    ILegalDocumentService legalDocService,
    ISystemRoleService roleAssignments,
    IUserService users,
    GovernanceBodyLinksService bodyLinks,
    GovernanceBodyRosters bodyRosters,
    GovernanceCaller caller) : IGovernanceIndexService
{
    public async Task<GovernanceIndexData> GetIndexDataAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var applications = await applicationDecisionService.GetUserApplicationsAsync(userId, ct);
        var latestApplication = applications.MaxBy(a => a.SubmittedAt);
        var statutesContent = await legalDocService.GetDocumentContentAsync("statutes", ct);

        var rosters = await GetRostersAsync(ct);
        var colaboradores = rosters[GovernanceBody.Colaboradores];
        var isApprovedColaborador = colaboradores.Contains(userId);

        var boardMemberIds = rosters[GovernanceBody.Board];
        var unvoted = boardMemberIds.Contains(userId)
            ? await applicationDecisionService.GetUnvotedApplicationCountAsync(userId, ct)
            : 0;

        var currentTier = rosters[GovernanceBody.Asociados].Contains(userId) ? MembershipTier.Asociado
            : isApprovedColaborador ? MembershipTier.Colaborador
            : MembershipTier.Volunteer;
        var memberSince = currentTier != MembershipTier.Volunteer || boardMemberIds.Contains(userId)
            ? await GetMemberSinceAsync(userId, applications, ct)
            : null;

        var yourAccess = (await bodyLinks.GetAllAsync(ct))
            .Where(l => rosters[l.Body].Contains(userId) && HasAnyLink(l))
            .Select(ToAccess)
            .ToList();

        return new GovernanceIndexData(
            statutesContent,
            latestApplication is not null,
            latestApplication?.Status,
            latestApplication?.MembershipTier,
            latestApplication?.SubmittedAt,
            latestApplication?.ResolvedAt,
            latestApplication?.TermExpiresAt,
            !applications.Any(a => a.Status == ApplicationStatus.Submitted),
            isApprovedColaborador,
            colaboradores.Count,
            rosters[GovernanceBody.Asociados].Count,
            boardMemberIds,
            unvoted,
            yourAccess,
            currentTier,
            memberSince);
    }

    public async Task<GovernanceBodyPageData> GetBodyPageAsync(GovernanceBody body, CancellationToken ct = default)
    {
        var roster = (await GetRostersAsync(ct))[body];
        var mayManage = await caller.IsBoardOrAdminAsync(ct);
        var seesLinks = mayManage || (caller.UserId is { } userId && roster.Contains(userId));
        var links = seesLinks ? (await bodyLinks.GetAllAsync(ct)).SingleOrDefault(l => l.Body == body) : null;
        return new GovernanceBodyPageData(
            body,
            roster,
            links is not null && HasAnyLink(links) ? ToAccess(links) : null,
            mayManage ? links ?? new GovernanceBodyLinks { Body = body } : null);
    }

    /// <summary>Approved tier in term, or the Board role, for accounts that are still active members.</summary>
    private async Task<IReadOnlyDictionary<GovernanceBody, IReadOnlyList<Guid>>> GetRostersAsync(CancellationToken ct)
    {
        var raw = await bodyRosters.GetAsync(ct);
        var infos = await users.GetUserInfosAsync(raw.Values.SelectMany(ids => ids), ct);
        return raw.ToDictionary(
            e => e.Key,
            e => (IReadOnlyList<Guid>)[.. e.Value.Where(id => infos.TryGetValue(id, out var info) && info.IsActive)]);
    }

    /// <summary>The earliest approved application or Board seat, whichever came first.</summary>
    private async Task<Instant?> GetMemberSinceAsync(
        Guid userId, IReadOnlyList<UserApplicationSnapshot> applications, CancellationToken ct)
    {
        return applications
            .Where(a => a.Status == ApplicationStatus.Approved)
            .Select(a => a.ResolvedAt)
            .Concat((await roleAssignments.GetByUserIdAsync(userId, ct))
                .Where(r => string.Equals(r.RoleName, RoleNames.Board, StringComparison.Ordinal))
                .Select(r => (Instant?)r.ValidFrom))
            .Min();
    }

    private static GovernanceBodyAccess ToAccess(GovernanceBodyLinks links) => new(
        links.Body,
        links.GoogleGroupEmail,
        [.. links.Files.Select(f => new GovernanceBodyAccessFile(f.Name, f.Url))]);

    private static bool HasAnyLink(GovernanceBodyLinks links) =>
        links.GoogleGroupPrefix is not null || links.Files.Count > 0;
}
