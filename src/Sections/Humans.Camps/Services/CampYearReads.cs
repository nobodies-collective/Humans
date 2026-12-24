namespace Humans.Camps.Services;

/// <summary>Public seasons by calendar year, for the callers outside the app that ask with a year.</summary>
internal static class CampYearReads
{
    /// <summary>One row per camp: its public season at the year's latest event that has one.</summary>
    internal static async Task<IReadOnlyList<(CampInfo Camp, CampSeasonInfo Season)>> GetPublicSeasonsForYearAsync(
        this ICampService camps, int year, CancellationToken ct = default)
    {
        var rows = new List<(CampInfo Camp, CampSeasonInfo Season)>();
        foreach (var campEvent in (await camps.GetSettingsAsync(ct)).Events
            .Where(e => e.Year == year)
            .OrderByDescending(e => e.GateOpeningDate))
        {
            rows.AddRange((await camps.GetCampsForEventAsync(campEvent.EventSettingsId, ct))
                .Select(camp => (camp, camp.Seasons.Single()))
                .Where(row => row.Item2.IsPublic));
        }
        return [.. rows.DistinctBy(row => row.Camp.Id)];
    }
}
