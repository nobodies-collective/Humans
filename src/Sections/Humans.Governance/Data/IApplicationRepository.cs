using Humans.Base.Interfaces.Repositories;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;
using NodaTime;
using MemberApplication = Humans.Governance.Domain.Application;

namespace Humans.Governance.Data;

internal interface IApplicationRepository : IRepository
{
    Task<MemberApplication?> GetByIdAsync(Guid applicationId, CancellationToken ct = default);

    /// <summary>Unordered; the caller orders for display.</summary>
    Task<IReadOnlyList<MemberApplication>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Backs the "one pending application per user" invariant in <c>SubmitAsync</c>.
    /// </summary>
    Task<bool> AnySubmittedForUserAsync(Guid userId, CancellationToken ct = default);

    Task<int> CountByStatusAsync(ApplicationStatus status, CancellationToken ct = default);

    /// <summary>
    /// Null <paramref name="status"/> means <see cref="ApplicationStatus.Submitted"/>, or any status
    /// when <paramref name="userId"/> narrows the list to one person.
    /// </summary>
    Task<(IReadOnlyList<MemberApplication> Items, int TotalCount)> GetFilteredAsync(
        ApplicationStatus? status,
        MembershipTier? tier,
        Guid? userId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task AddAsync(MemberApplication application, CancellationToken ct = default);

    /// <summary>
    /// Persists the mutated application, optional tier grant and deletion of every <c>BoardVote</c> row for it in one
    /// <c>SaveChangesAsync</c>.
    /// </summary>
    Task FinalizeAsync(MemberApplication application, CancellationToken ct = default, MembershipTierRecord? tierGrant = null);

    /// <summary>Distinct voters on this application.</summary>
    Task<IReadOnlyList<Guid>> GetVoterIdsForApplicationAsync(Guid applicationId, CancellationToken ct = default);

    /// <summary>Includes <c>BoardVotes</c>; unordered.</summary>
    Task<IReadOnlyList<MemberApplication>> GetAllSubmittedWithVotesAsync(
        CancellationToken ct = default);

    /// <summary>
    /// One row per (applicationId, boardMemberUserId): an existing vote is
    /// overwritten, never appended to. Persists atomically.
    /// </summary>
    Task UpsertBoardVoteAsync(
        Guid applicationId,
        Guid boardMemberUserId,
        VoteChoice vote,
        Instant now,
        CancellationToken ct = default);

    /// <summary>Every vote these ids cast. Votes on a decided application are already gone.</summary>
    Task<IReadOnlyList<BoardVote>> GetBoardVotesCastAsync(
        IReadOnlyCollection<Guid> boardMemberUserIds, CancellationToken ct = default);

    Task<int> GetUnvotedCountForBoardMemberAsync(
        Guid boardMemberUserId, CancellationToken ct = default);

    /// <summary>Unordered applications excluding <see cref="ApplicationStatus.Withdrawn"/>.</summary>
    Task<IReadOnlyList<MemberApplication>> GetNonWithdrawnAsync(CancellationToken ct = default);

    /// <summary>
    /// Returns the latest Approved application per user and tier when its <c>TermExpiresAt</c> falls
    /// between <paramref name="today"/> (inclusive) and
    /// <paramref name="reminderThreshold"/> (inclusive) and whose
    /// <c>RenewalReminderSentAt</c> is still null. Read-only.
    /// </summary>
    Task<IReadOnlyList<MemberApplication>> GetExpiringApplicationsNeedingReminderAsync(
        LocalDate today, LocalDate reminderThreshold, CancellationToken ct = default);

    /// <summary>Distinct <c>(UserId, MembershipTier)</c> pairs across every Submitted application.</summary>
    Task<IReadOnlySet<(Guid UserId, MembershipTier Tier)>> GetPendingApplicationUserTiersAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Stamps <c>Application.RenewalReminderSentAt</c> to
    /// <paramref name="sentAt"/>. No-op if the application does not exist.
    /// </summary>
    Task MarkRenewalReminderSentAsync(
        Guid applicationId, Instant sentAt, CancellationToken ct = default);

    /// <summary>
    /// Returns the distinct user ids of every Approved application for
    /// <paramref name="tier"/> whose term is still active on
    /// <paramref name="today"/> (<c>TermExpiresAt</c> is null or on/after
    /// <paramref name="today"/>).
    /// </summary>
    Task<IReadOnlyList<Guid>> GetActiveApprovedTierUserIdsAsync(
        MembershipTier tier, LocalDate today, CancellationToken ct = default);

    Task<bool> HasActiveApprovedTierAsync(
        Guid userId, MembershipTier tier, LocalDate today, CancellationToken ct = default);

    /// <summary>
    /// Active-approved non-Volunteer tiers other than <paramref name="excludeTier"/>,
    /// one arbitrary row per user: the tier a member falls back to when
    /// <paramref name="excludeTier"/> lapses.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, MembershipTier>> GetOtherActiveTierAssignmentsAsync(
        MembershipTier excludeTier, LocalDate today, CancellationToken ct = default);

    /// <summary>
    /// GDPR Art. 17: clears the applicant's free text and the notes on their applications and Board
    /// votes, plus the notes the user wrote as reviewer or Board member. Keeps the tier, status
    /// and date skeleton.
    /// </summary>
    Task<int> ScrubFreeTextForUserAsync(Guid userId, Instant updatedAt, CancellationToken ct = default);

    /// <summary>
    /// Plain re-FK: no conflict rule, no dedup — every row is preserved,
    /// because a person may hold applications on both sides.
    /// </summary>
    Task ReassignApplicationsToUserAsync(
        Guid sourceUserId,
        Guid targetUserId,
        Instant updatedAt,
        CancellationToken ct = default);
}
