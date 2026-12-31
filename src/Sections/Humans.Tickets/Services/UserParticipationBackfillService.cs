using System.Globalization;
using CsvHelper;
using Humans.Base.Csv;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;

namespace Humans.Tickets.Services;

internal sealed class UserParticipationBackfillService(
    IEventParticipationManagement participations,
    ISettingsService settingsService,
    TicketsCaller ticketsCaller) : IUserParticipationBackfillService
{
    public async Task<IReadOnlyList<EventSettingsInfo>> GetEventsAsync(CancellationToken ct = default) =>
        [.. (await settingsService.GetAllEventSettingsAsync(ct))
            .Where(e => e.Status != EventSettingsStatus.Deleted)
            .OrderByDescending(e => e.GateOpeningDate)];

    public async Task<ParticipationBackfillResult> PreviewCsvAsync(
        Guid eventSettingsId, string? csvData, CancellationToken ct = default)
    {
        var (evt, entries, error) = await ReadCsvAsync(eventSettingsId, csvData, ct);
        if (error is not null) return ParticipationBackfillResult.Failure(error);

        using var preview = new StringWriter(CultureInfo.InvariantCulture);
        using (var csv = CsvWriter.Create(preview, HumansCsv.WriteConfig(), leaveOpen: true))
        {
            csv.WriteRow("UserId", "Status");
            foreach (var entry in entries)
                csv.WriteRow(entry.UserId, entry.Status);
        }
        var previewCsv = preview.ToString();
        return new ParticipationBackfillResult(true,
            $"Review {entries.Count} valid participation row(s) for {evt!.EventName} before importing.", entries.Count, previewCsv);
    }

    public async Task<ParticipationBackfillResult> ImportCsvAsync(
        Guid eventSettingsId, string? csvData, CancellationToken ct = default)
    {
        var (evt, entries, error) = await ReadCsvAsync(eventSettingsId, csvData, ct);
        if (error is not null) return ParticipationBackfillResult.Failure(error);

        var count = await participations.BackfillParticipationsAsync(evt!.Id, entries, ct);
        return ParticipationBackfillResult.Success(count, evt.EventName);
    }

    private async Task<(EventSettingsInfo? Event, IReadOnlyList<(Guid UserId, ParticipationStatus Status)> Entries, string? Error)>
        ReadCsvAsync(Guid eventSettingsId, string? csvData, CancellationToken ct)
    {
        await ticketsCaller.RequireAdminAsync(ct);
        if (await settingsService.GetEventSettingsByIdAsync(eventSettingsId, ct) is not { } evt)
            return (null, [], "Please choose an event.");

        if (string.IsNullOrWhiteSpace(csvData))
            return (null, [], "Please provide CSV data with UserId and Status columns.");

        var entries = ParseEntries(csvData);
        return entries.Count == 0 ? (null, [], "No valid entries found in the CSV data.") : (evt, entries, null);
    }

    /// <summary>An optional header row is skipped; rows without a defined status are dropped (the caller reports a
    /// count).</summary>
    private static List<(Guid UserId, ParticipationStatus Status)> ParseEntries(string csvData)
    {
        var entries = new List<(Guid UserId, ParticipationStatus Status)>();
        using var csv = CsvReader.FromText(csvData, HumansCsv.ReadConfig() with { HasHeader = false });

        while (csv.Read())
        {
            if (csv.FieldCount < 2) continue;
            var first = csv.GetString(0);
            if (!Guid.TryParse(first, out var userId)) continue;
            if (!Enum.TryParse<ParticipationStatus>(csv.GetString(1), ignoreCase: true, out var status) ||
                !Enum.IsDefined(status)) continue;

            entries.Add((userId, status));
        }

        return entries;
    }
}
