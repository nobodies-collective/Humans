using Humans.Base.Enums;
using NodaTime;

namespace Humans.Camps.Contracts;

public sealed record CampSettingsInfo
{
    /// <summary>Settings' active event; null before one exists.</summary>
    public Guid? ActiveEventSettingsId { get; init; }

    /// <summary>Every non-deleted Settings event; callers choose display order.</summary>
    public IReadOnlyList<CampEventRegistration> Events { get; init; } = [];

    /// <summary>Latest seasons' name lock date per open event.</summary>
    public IReadOnlyDictionary<Guid, LocalDate?> NameLockDates { get; init; } =
        new Dictionary<Guid, LocalDate?>();

    public CampEventRegistration? ActiveEvent =>
        Events.FirstOrDefault(e => e.EventSettingsId == ActiveEventSettingsId);

    /// <summary>Events open for camp registration; callers choose display order.</summary>
    public IReadOnlyList<CampEventRegistration> OpenEvents => [.. Events.Where(e => e.RegistrationOpen)];
}

public sealed record CampEventRegistration(Guid EventSettingsId, string EventName, int Year, bool RegistrationOpen)
{
    /// <summary>Gate opening date for event selection and presentation ordering.</summary>
    public LocalDate GateOpeningDate { get; init; }

    /// <summary>Markdown shown at the top of the Register page while this event takes registrations.</summary>
    public string? RegistrationInfo { get; init; }
}

/// <summary>
/// One per camp in the cached projection; event-keyed reads filter it rather than caching separately.
/// </summary>
/// <remarks>
/// <see cref="CampSeasonInfo.EeGrantedCount"/> counts Active rows only, for display. The slot-cap check
/// also counts consumed grants kept on Removed rows, so the two numbers differ by design.
/// </remarks>
public sealed record CampInfo(
    Guid Id,
    string Slug,
    string ContactEmail,
    string ContactPhone,
    bool IsSwissCamp,
    int TimesAtNowhere,
    IReadOnlyList<CampSeasonInfo> Seasons)
{
    public string? WebOrSocialUrl { get; init; }

    public IReadOnlyList<CampLink>? Links { get; init; }

    public bool HideHistoricalNames { get; init; }

    public IReadOnlyList<string> HistoricalNames { get; init; } = [];

    public IReadOnlyList<CampImageSummary> Images { get; init; } = [];

    /// <summary>The camp's leads, in every season it has.</summary>
    public IReadOnlyList<Guid> LeadUserIds { get; init; } = [];

    /// <summary>The season of the latest event by gate opening, whatever its status.</summary>
    public CampSeasonInfo? Active => Seasons.MaxBy(s => s.EventGateOpeningDate);

    public CampSeasonInfo? GetSeasonForEvent(Guid eventSettingsId, bool fallbackToLatestSeason = false) =>
        Seasons.FirstOrDefault(s => s.EventSettingsId == eventSettingsId)
        ?? (fallbackToLatestSeason ? Active : null);

    /// <summary>The user's state in the camp's public season for the event membership requests go to.</summary>
    public CampMembershipState GetMembershipState(Guid userId, Guid eventSettingsId)
    {
        var season = Seasons.FirstOrDefault(s => s.IsPublic && s.EventSettingsId == eventSettingsId);
        if (season is null)
        {
            return new CampMembershipState(null, null, null, CampMemberStatusSummary.NoOpenSeason);
        }

        return season.GetMembershipState(userId);
    }

    public bool IsLead(Guid userId) => LeadUserIds.Contains(userId);

    /// <summary>A lead, or a workshop lead for the specified event.</summary>
    public bool IsEventManager(Guid userId, Guid? eventSettingsId) =>
        IsLead(userId) || Seasons.Any(season =>
            season.EventSettingsId == eventSettingsId && season.WorkshopLeadUserIds.Contains(userId));
}

public sealed record CampSeasonInfo(
    Guid Id,
    Guid CampId,
    LocalDate? NameLockDate,
    string Name,
    string BlurbShort,
    string Languages,
    IReadOnlyList<CampVibe> Vibes,
    CampSeasonStatus Status,
    YesNoMaybe AcceptingMembers,
    YesNoMaybe KidsWelcome,
    AdultPlayspacePolicy AdultPlayspace,
    int MemberCount,
    SoundZone? SoundZone,
    SpaceSize? SpaceRequirement,
    ElectricalGrid? ElectricalGrid,
    int EeSlotCount,
    int? EeGrantedCount,
    int? JoinedMemberCount)
{
    /// <summary>Settings' event this season belongs to.</summary>
    public required Guid EventSettingsId { get; init; }

    public string EventName { get; init; } = string.Empty;

    public LocalDate EventGateOpeningDate { get; init; }

    public string BlurbLong { get; init; } = string.Empty;

    public KidsVisitingPolicy KidsVisiting { get; init; }

    public string? KidsAreaDescription { get; init; }

    public PerformanceSpaceStatus HasPerformanceSpace { get; init; }

    public string? PerformanceTypes { get; init; }

    public IReadOnlyList<CampSeasonMemberInfo> Members { get; init; } = [];

    public IReadOnlyList<Guid> WorkshopLeadUserIds { get; init; } = [];

    /// <summary>Listed in the directory and open for camp management. Full is informational only.</summary>
    public bool IsPublic => Status is CampSeasonStatus.Active or CampSeasonStatus.Full;

    public IReadOnlyList<CampSeasonMemberInfo> ActiveMembers =>
        [.. Members.Where(member => member.Status == CampMemberStatus.Active)];

    public IReadOnlyList<CampSeasonMemberInfo> PendingMembers =>
        [.. Members.Where(member => member.Status == CampMemberStatus.Pending)];

    public CampMembershipState GetMembershipState(Guid userId)
    {
        var member = Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null)
        {
            return new CampMembershipState(EventName, Id, null, CampMemberStatusSummary.None);
        }

        var status = member.Status == CampMemberStatus.Active
            ? CampMemberStatusSummary.Active
            : CampMemberStatusSummary.Pending;

        return new CampMembershipState(EventName, Id, member.Id, status);
    }

    public bool IsNameLocked(LocalDate today) =>
        NameLockDate.HasValue && today >= NameLockDate.Value;
}

public sealed record CampSeasonMemberInfo(
    Guid Id,
    Guid UserId,
    CampMemberStatus Status,
    Instant RequestedAt,
    bool HasEarlyEntry)
{
    /// <summary>Active role names and priorities; callers choose display order.</summary>
    public IReadOnlyList<(string Name, int SortOrder)> Roles { get; init; } = [];
}

public record CampMembershipState(
    string? OpenEventName,
    Guid? OpenSeasonId,
    Guid? CampMemberId,
    CampMemberStatusSummary Status);

public enum CampMemberStatusSummary
{
    NoOpenSeason,
    /// <summary>The open season has no row for this human.</summary>
    None,
    Pending,
    Active,
}

public record CampSeasonData(
    string BlurbLong,
    string BlurbShort,
    string Languages,
    YesNoMaybe AcceptingMembers,
    YesNoMaybe KidsWelcome,
    KidsVisitingPolicy KidsVisiting,
    string? KidsAreaDescription,
    PerformanceSpaceStatus HasPerformanceSpace,
    string? PerformanceTypes,
    List<CampVibe> Vibes,
    AdultPlayspacePolicy AdultPlayspace,
    int MemberCount,
    SpaceSize? SpaceRequirement,
    SoundZone? SoundZone,
    ElectricalGrid? ElectricalGrid);

public record CampImageSummary(
    Guid Id,
    string Url,
    int SortOrder);
