using Humans.Calendar.Contracts;
using Humans.Governance.Services.Dtos;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Governance.Services.Contributors;

/// <summary>
/// Announced General Assemblies, for the people in the association: Asociados, Colaboradores and the Board. Before the
/// announcement the agenda is the Board's draft, so the meeting is not on any calendar either.
/// </summary>
internal sealed class GeneralAssemblyCalendarContributor(
    IAssemblyVoteService votes, GovernanceBodyRosters rosters, IStringLocalizer<GovernanceResource> localizer) : ICalendarFeedContributor
{
    private const string SourceName = "Governance";

    // No end time is stored; two hours blocks the meeting in members' calendars without a schema change.
    private static readonly Duration AssumedLength = Duration.FromHours(2);

    public async Task<IReadOnlyList<CalendarFeedItem>> GetCalendarItemsForUserAsync(
        Guid userId, CancellationToken ct) =>
        (await rosters.GetAsync(ct)).Values.Any(body => body.Contains(userId))
            ? [.. (await votes.GetAssembliesAsync(ct)).Where(a => a.AnnouncedAt is not null).Select(ToItem)]
            : [];

    private CalendarFeedItem ToItem(GeneralAssemblyListItem a) => new(
        $"general-assembly-{a.Id}@humans.nobodies.team",
        SourceName,
        localizer["Governance_Assembly_Title"].Value,
        string.IsNullOrWhiteSpace(a.Intro) ? null : a.Intro,
        a.StartsAt,
        a.StartsAt + AssumedLength,
        a.MeetingUrl is null ? a.Location : null,
        $"/Governance/Assembly/{a.Id}",
        CalendarItemKinds.Assembly,
        LocationUrl: a.MeetingUrl);
}
