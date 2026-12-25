using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Gdpr.Contracts;
using Humans.Governance.Contracts;
using Humans.Governance.Data;
using Humans.Governance.Domain;
using Humans.Users.Contracts;
using NodaTime;
using MemberApplication = Humans.Governance.Domain.Application;

namespace Humans.Governance.Services;

internal sealed class MembershipTierService(
    IMembershipTierRepository repo,
    IApplicationRepository applications,
    IUserService users,
    IAuditLogService audit,
    CachingGovernanceService cache,
    IClock clock) : IGovernanceService, IUserDataContributor, IUserMerge
{
    internal const string MembershipTierSlice = "MembershipTier";

    public Task<IReadOnlyList<Guid>> GetActiveApprovedTierUserIdsAsync(
        MembershipTier tier, LocalDate today, CancellationToken ct = default) =>
        applications.GetActiveApprovedTierUserIdsAsync(tier, today, ct);

    public Task<bool> HasActiveApprovedTierAsync(
        Guid userId, MembershipTier tier, LocalDate today, CancellationToken ct = default) =>
        applications.HasActiveApprovedTierAsync(userId, tier, today, ct);

    public async Task<MembershipTier> GetMembershipTierAsync(Guid userId, CancellationToken ct = default)
    {
        var info = await users.GetUserInfoAsync(userId, ct);
        var row = await repo.GetAsync(info?.Id ?? userId, ct);
        return row is null ? MembershipTier.Volunteer
            : (await TiersInTermAsync([row], ct)).GetValueOrDefault(row.UserId, MembershipTier.Volunteer);
    }

    /// <summary>Every member whose tier is not Volunteer, keyed by user id.</summary>
    public async Task<IReadOnlyDictionary<Guid, MembershipTier>> GetMembershipTiersAsync(CancellationToken ct = default)
    {
        return await TiersInTermAsync(await repo.GetAllAsync(ct), ct);
    }

    /// <summary>
    /// A lapsed term stops counting the day after it ends, whether or not the expiry job has run yet: the member reads
    /// as the other tier they still hold, else is left out.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, MembershipTier>> TiersInTermAsync(
        IReadOnlyCollection<MembershipTierRecord> rows, CancellationToken ct)
    {
        var today = clock.GetCurrentInstant().InUtc().Date;
        var held = rows.Where(r => r.Tier != MembershipTier.Volunteer).ToLookup(r => r.ExpiresAt < today);
        var tiers = held[false].ToDictionary(r => r.UserId, r => r.Tier);
        foreach (var lapsed in held[true].GroupBy(r => r.Tier))
        {
            var others = await applications.GetOtherActiveTierAssignmentsAsync(lapsed.Key, today, ct);
            foreach (var row in lapsed)
            {
                if (others.TryGetValue(row.UserId, out var other))
                    tiers[row.UserId] = other;
            }
        }
        return tiers;
    }

    public async Task<IReadOnlyList<(Guid UserId, MembershipTier NewTier)>> ExpireAsync(
        MembershipTier tier, LocalDate today, CancellationToken ct = default)
    {
        var inTerm = (await applications.GetActiveApprovedTierUserIdsAsync(tier, today, ct)).ToHashSet();
        var otherTierByUser = await applications.GetOtherActiveTierAssignmentsAsync(tier, today, ct);
        var now = clock.GetCurrentInstant();

        var result = new List<(Guid UserId, MembershipTier NewTier)>();
        foreach (var userId in (await repo.GetAllAsync(ct)).Where(r => r.Tier == tier).Select(r => r.UserId))
        {
            if (inTerm.Contains(userId))
                continue;

            var newTier = otherTierByUser.GetValueOrDefault(userId, MembershipTier.Volunteer);
            var granting = newTier == MembershipTier.Volunteer
                ? null
                : LatestActiveApproved(await applications.GetByUserIdAsync(userId, ct), newTier, today);
            var displayName = (await users.GetUserInfoAsync(userId, ct))?.BurnerName ?? "Unknown";
            try
            {
                await repo.UpsertAsync(new MembershipTierRecord
                {
                    UserId = userId,
                    Tier = newTier,
                    GrantedAt = now,
                    ExpiresAt = granting?.TermExpiresAt,
                    GrantedByApplicationId = granting?.Id,
                }, ct);
            }
            finally
            {
                cache.Clear();
            }
            await audit.LogAsync(
                GovernanceAuditActions.TierDowngraded, "Profile", userId,
                $"Membership tier changed to {newTier} for {displayName} due to {tier} term expiry",
                nameof(Jobs.MembershipTierExpiryJob),
                targetId: userId, targetType: AuditSubjectTypes.User);
            result.Add((userId, newTier));
        }
        return result;
    }

    private static MemberApplication? LatestActiveApproved(
        IEnumerable<MemberApplication> apps, MembershipTier tier, LocalDate today) =>
        apps.Where(a => a.Status == ApplicationStatus.Approved && a.MembershipTier == tier
                && (a.TermExpiresAt is null || a.TermExpiresAt >= today))
            .MaxBy(a => a.ResolvedAt);

    public async Task ReassignAsync(
        Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now, CancellationToken ct)
    {
        _ = actorUserId;
        _ = now;
        try
        {
            await repo.ReassignAsync(mergedFromUserId, mergedToUserId, ct);
        }
        finally
        {
            cache.Clear();
        }
    }

    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var info = await users.GetUserInfoAsync(userId, ct);
        var row = await repo.GetAsync(info?.Id ?? userId, ct);
        object? data = row is not null
            ? new
            {
                row.Tier,
                GrantedAt = row.GrantedAt.ToIso8601(),
                ExpiresAt = row.ExpiresAt.ToInvariantDate(),
                row.GrantedByApplicationId,
            }
            : null;
        return [new UserDataSlice(MembershipTierSlice, data)];
    }

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [MembershipTierSlice] =
                "Retained: the member's tier, its grant date, term end and granting application are " +
                "the association's register of members (Ley Orgánica 1/2002 Art. 14; GDPR Art. 17(3)(b)). " +
                "The row holds no free text.",
        };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    /// <summary>Nothing to erase: the whole slice is retained (see <see cref="ErasureDeclaration"/>).</summary>
    public Task EraseForUserAsync(Guid userId, CancellationToken ct) => Task.CompletedTask;
}
