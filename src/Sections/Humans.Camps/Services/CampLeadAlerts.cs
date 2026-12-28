namespace Humans.Camps.Services;

internal static class CampLeadAlerts
{
    /// <summary>
    /// Who hears about a season's requests and messages. A renewed season starts without leads; until it has its own,
    /// the leads of the camp's other seasons stand in, so <paramref name="camp"/> must carry all its seasons.
    /// </summary>
    public static IReadOnlyList<Guid> LeadsToAlert(this CampInfo camp, CampSeasonInfo season) =>
        season.LeadUserIds.Count > 0
            ? season.LeadUserIds
            : [.. camp.Seasons.SelectMany(s => s.LeadUserIds).Distinct()];
}
