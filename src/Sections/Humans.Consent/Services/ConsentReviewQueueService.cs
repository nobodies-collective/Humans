using Humans.Consent.Contracts;
using Humans.Onboarding.Contracts;
using Humans.Users.Contracts;

namespace Humans.Consent.Services;

internal sealed class ConsentReviewQueueService(
    IUserService userService,
    IConsentService consentService,
    ConsentReviewService consentWrite,
    ConsentCaller consentCaller,
    HoldListService holdList,
    NameCheckService nameCheck,
    ILogger<ConsentReviewQueueService> logger) : IConsentReviewQueueService
{
    public async Task<ReviewQueueData> GetReviewQueueAsync(CancellationToken ct = default)
    {
        // An unresolved Flagged check stays in the queue even if an admin override set IsApproved, so a CC can
        // resolve it. Rejected members are excluded: Clear is blocked on them, so the row couldn't be resolved.
        var all = await userService.GetAllUserInfosAsync(ct).ConfigureAwait(false);
        var reviews = await consentService.GetConsentReviewsAsync(ct);
        var (pending, flagged) = PartitionReviewQueue(all, reviews);

        var allUserIds = flagged.Concat(pending).Select(u => u.Id).ToList();

        var consentProgress = new Dictionary<Guid, ConsentProgress>();
        foreach (var userId in allUserIds)
        {
            consentProgress[userId] = await consentService.GetConsentProgressAsync(userId, ct);
        }

        var marks = await GetNameMarksAsync([.. flagged, .. pending], ct);

        return new ReviewQueueData(SuspiciousFirst(pending), SuspiciousFirst(flagged), consentProgress, marks);

        List<UserInfo> SuspiciousFirst(List<UserInfo> rows) =>
            [.. rows.OrderBy(u => marks.GetValueOrDefault(u.Id)?.Concern switch { null => 2, NameConcern.AiHint => 1, _ => 0 })];
    }

    /// <summary>The fixed rules first; the model's hint only where they are silent.</summary>
    private async Task<Dictionary<Guid, NameMark>> GetNameMarksAsync(
        IReadOnlyCollection<UserInfo> people, CancellationToken ct)
    {
        var screen = await holdList.GetScreenAsync(ct);
        var reasons = await nameCheck.GetReasonsAsync(people, ct);
        var marks = new Dictionary<Guid, NameMark>();
        foreach (var person in people)
        {
            if (screen.Check(person.FirstName, person.LastName) is { } concern)
                marks[person.Id] = new NameMark(concern);
            else if (reasons.TryGetValue(person.Id, out var reason))
                marks[person.Id] = new NameMark(NameConcern.AiHint, reason);
        }
        return marks;
    }

    public async Task<IReadOnlyList<NameCheckRow>> GetNameCheckAsync(CancellationToken ct = default)
    {
        var reviews = await consentService.GetConsentReviewsAsync(ct);
        var people = (await userService.GetAllUserInfosAsync(ct)).Where(u => u.IsActive && !u.IsFake).ToList();
        var marks = await GetNameMarksAsync(people, ct);

        return
        [
            .. people
                .Where(u => marks.ContainsKey(u.Id))
                .Select(u => new NameCheckRow(u.Id, u.FullName, marks[u.Id],
                    reviews.GetValueOrDefault(u.Id)?.Status, u.Profile!.CreatedAt))
                .OrderBy(r => r.Mark.Concern)
                .ThenByDescending(r => r.JoinedAt),
        ];
    }

    // Bulk clear's eligibility is defined as "a row in the queue", so it partitions here too and the two can't
    // drift. Both callers depend on the order.
    private static (List<UserInfo> Pending, List<UserInfo> Flagged) PartitionReviewQueue(
        IReadOnlyCollection<UserInfo> all, IReadOnlyDictionary<Guid, ConsentReviewInfo> reviews)
    {
        ConsentReviewInfo ReviewOf(UserInfo u) => reviews.GetValueOrDefault(u.Id) ?? ConsentReviewInfo.None();

        var flagged = all
            .Where(u => ReviewOf(u).IsConsentCheckFlagged(u))
            .OrderBy(u => u.Profile!.CreatedAt)
            .ToList();

        var pending = all
            .Where(u => ReviewOf(u).NeedsConsentReview(u) && !ReviewOf(u).IsConsentCheckFlagged(u))
            .OrderBy(u => u.Profile!.CreatedAt)
            .ToList();

        return (pending, flagged);
    }

    public async Task<ReviewDetailData> GetReviewDetailAsync(Guid userId, CancellationToken ct = default)
    {
        var info = await userService.GetUserInfoAsync(userId, ct);
        var profile = info?.Profile;

        if (profile is null)
            return new ReviewDetailData(null, 0, 0);

        var review = await consentService.GetConsentReviewAsync(userId, ct);

        var progress = await consentService.GetConsentProgressAsync(userId, ct);

        return new ReviewDetailData(
            new ReviewProfileDetail(
                info!.FirstName,
                info.LastName,
                review.Status,
                review.Notes,
                profile.CreatedAt,
                (await GetNameMarksAsync([info], ct)).GetValueOrDefault(info.Id)),
            progress.SignedCount,
            progress.RequiredCount);
    }

    public async Task<OnboardingResult> ClearAsync(Guid userId, string? notes, CancellationToken ct = default) =>
        await consentWrite.RecordConsentCheckAsync(
            userId, ConsentCheckStatus.Cleared, await consentCaller.RequireReviewerAsync(ct), notes, ct);

    public async Task<int> BulkClearAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        var reviewerId = await consentCaller.RequireReviewerAsync(ct);
        if (userIds.Count == 0)
            return 0;

        // Not GetReviewQueueAsync: that builds the page's render payload, all discarded here.
        var selected = userIds.ToHashSet();
        var all = await userService.GetAllUserInfosAsync(ct).ConfigureAwait(false);
        var (pending, flagged) = PartitionReviewQueue(all, await consentService.GetConsentReviewsAsync(ct));
        var eligibleUserIds = pending
            .Concat(flagged)
            .Where(u => selected.Contains(u.Id))
            .Select(u => u.Id)
            .ToList();

        var cleared = 0;
        foreach (var userId in eligibleUserIds)
        {
            var result = await consentWrite.RecordConsentCheckAsync(
                userId, ConsentCheckStatus.Cleared, reviewerId, notes: null, ct);
            if (result.Success)
                cleared++;
            else
                logger.LogWarning("BulkClear: skipped user {UserId}: {ErrorKey}", userId, result.ErrorKey);
        }

        return cleared;
    }

    public async Task<OnboardingResult> FlagAsync(Guid userId, string? notes, CancellationToken ct = default) =>
        await consentWrite.RecordConsentCheckAsync(
            userId, ConsentCheckStatus.Flagged, await consentCaller.RequireReviewerAsync(ct), notes, ct);
}
