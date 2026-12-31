using Humans.Base.Interfaces;
using Humans.Settings.Contracts;

namespace Humans.Tickets.Services;

internal interface IUserParticipationBackfillService : IApplicationService
{
    /// <summary>Events an admin can backfill, newest first; deleted ones aside.</summary>
    Task<IReadOnlyList<EventSettingsInfo>> GetEventsAsync(CancellationToken ct = default);

    /// <summary>Admin only. Parses the CSV for review before import.</summary>
    Task<ParticipationBackfillResult> PreviewCsvAsync(Guid eventSettingsId, string? csvData, CancellationToken ct = default);
    /// <summary>Admin only. Writes the confirmed rows and audits changed records.</summary>
    Task<ParticipationBackfillResult> ImportCsvAsync(Guid eventSettingsId, string? csvData, CancellationToken ct = default);
}

internal sealed record ParticipationBackfillResult(bool Succeeded, string Message, int Count = 0, string? PreviewCsv = null)
{
    public static ParticipationBackfillResult Success(int count, string eventName) =>
        new(true, $"Successfully backfilled {count} participation records for {eventName}.", count);

    public static ParticipationBackfillResult Failure(string message) => new(false, message);
}
