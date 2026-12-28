using Humans.Base.Interfaces;

namespace Humans.Campaigns.Contracts;

/// <summary>Cross-section campaign code tracking.</summary>
public interface ICampaignService : IApplicationService
{
    /// <summary>
    /// Active and Completed campaigns, with recipient ids and display names. The caller correlates redemptions against
    /// ticket orders.
    /// </summary>
    Task<CampaignCodeTrackingData> GetCodeTrackingAsync(CancellationToken ct = default);
}
