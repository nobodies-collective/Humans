using Humans.Base.Interfaces;
using Humans.Settings.Contracts;

namespace Humans.MailingList.Services;

/// <summary>Account/profile/ticket coverage, optionally scoped to one event's tickets.</summary>
internal interface IAudienceSegmentationService : IApplicationService
{
    Task<AudienceSegmentation> GetAudienceSegmentationAsync(Guid? eventId, CancellationToken ct = default);
}

internal sealed record AudienceSegmentation(
    int TotalAccounts,
    int WithTicket,
    int WithProfile,
    int WithBoth,
    int WithNeither,
    IReadOnlyList<EventSettingsInfo> Events,
    EventSettingsInfo? SelectedEvent);
