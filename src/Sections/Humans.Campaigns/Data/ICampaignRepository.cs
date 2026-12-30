using Humans.Base.Interfaces.Repositories;
using Humans.Campaigns.Domain;
using Humans.Base.Enums;
using NodaTime;

namespace Humans.Campaigns.Data;

internal interface ICampaignRepository : IRepository
{
    /// <summary>With codes and grants. Read-only.</summary>
    Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Detached, without navigations, for <see cref="UpdateCampaignAsync"/>.</summary>
    Task<Campaign?> FindForMutationAsync(Guid id, CancellationToken ct = default);

    /// <summary>Detached, with codes, for <see cref="UpdateCampaignAsync"/>.</summary>
    Task<Campaign?> FindForMutationWithCodesAsync(Guid id, CancellationToken ct = default);

    /// <summary>With codes and grants. Unordered.</summary>
    Task<List<Campaign>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Active and Completed campaigns, read apart from <see cref="GetCodeTrackingGrantRowsAsync"/> so a campaign with
    /// no grants still gets a row.
    /// </summary>
    Task<IReadOnlyList<CampaignCodeTrackingSummaryRow>> GetCodeTrackingSummariesAsync(
        CancellationToken ct = default);

    /// <summary>Every grant on an Active or Completed campaign. Rows carry the user id only.</summary>
    Task<IReadOnlyList<CampaignCodeTrackingGrantRow>> GetCodeTrackingGrantRowsAsync(
        CancellationToken ct = default);

    Task AddCampaignAsync(Campaign campaign, CancellationToken ct = default);

    /// <summary>
    /// Takes an entity from <see cref="FindForMutationAsync"/> or <see cref="FindForMutationWithCodesAsync"/>.
    /// </summary>
    Task UpdateCampaignAsync(Campaign campaign, CancellationToken ct = default);

    /// <summary>Atomic. No-op when the list is empty.</summary>
    Task AddCampaignCodesAsync(IReadOnlyList<CampaignCode> codes, CancellationToken ct = default);

    /// <summary>Never granted, in import order, up to <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<CampaignCode>> GetAvailableCodesAsync(
        Guid campaignId, int limit, CancellationToken ct = default);

    /// <summary>Never granted.</summary>
    Task<int> CountAvailableCodesAsync(Guid campaignId, CancellationToken ct = default);

    /// <summary>Grants in Active or Completed campaigns only. With campaign and code. Unordered. Read-only.</summary>
    Task<IReadOnlyList<CampaignGrant>> GetGrantsForUserAsync(
        Guid userId, CancellationToken ct = default);

    /// <summary>With campaign and code. Read-only.</summary>
    Task<IReadOnlyList<CampaignGrant>> GetAllGrantsForUserAsync(
        Guid userId, CancellationToken ct = default);

    /// <summary>Read-only.</summary>
    Task<GrantWithSendContext?> GetGrantForResendAsync(Guid grantId, CancellationToken ct = default);

    /// <summary>Null when the grant does not exist.</summary>
    Task<Guid?> GetCampaignIdForGrantAsync(Guid grantId, CancellationToken ct = default);

    Task<HashSet<Guid>> GetAlreadyGrantedUserIdsAsync(
        Guid campaignId, CancellationToken ct = default);

    /// <summary>Commits immediately, one grant at a time.</summary>
    Task AddGrantAsync(CampaignGrant grant, CancellationToken ct = default);

    Task<IReadOnlyList<GrantExportRow>> GetGrantsForUserExportAsync(
        Guid userId, CancellationToken ct = default);

    /// <summary>Marks each code spent, so it is not handed out again.</summary>
    Task<int> DeleteGrantsForUserAsync(Guid userId, Instant deletedAt, CancellationToken ct = default);

    /// <summary>
    /// On a same-campaign collision the target's grant wins and the source's is dropped, its code marked spent
    /// at <paramref name="updatedAt"/>.
    /// </summary>
    Task ReassignGrantsToUserAsync(
        Guid sourceUserId,
        Guid targetUserId,
        Instant updatedAt,
        CancellationToken ct = default);
}

/// <summary>The recipient's address comes from the resolved <c>UserInfo</c>, not from here.</summary>
internal sealed record GrantWithSendContext(
    Guid UserId,
    Guid CampaignId,
    string CampaignTitle,
    string CodeString,
    string CampaignEmailSubject,
    string CampaignEmailBodyTemplate,
    string? CampaignReplyToAddress,
    CampaignStatus CampaignStatus);

/// <summary>Grant totals are aggregated in the service from <see cref="ICampaignRepository.GetCodeTrackingGrantRowsAsync"/>.</summary>
internal sealed record CampaignCodeTrackingSummaryRow(
    Guid CampaignId,
    string CampaignTitle,
    Instant CreatedAt);

internal sealed record CampaignCodeTrackingGrantRow(
    Guid CampaignId,
    string CampaignTitle,
    Guid UserId,
    string? Code);

internal sealed record GrantExportRow(
    string CampaignTitle,
    string Code,
    Instant AssignedAt,
    Instant? RedeemedAt,
    EmailOutboxStatus? LatestEmailStatus);
