using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Agent.Models;

internal sealed record AgentUserContext(
    string DisplayName,
    string PreferredLocale,
    string Tier,
    UserState? AccountState,
    IReadOnlyList<(string RoleName, string ExpiresIsoDate)> SystemRoles,
    IReadOnlyList<TeamMembership> Teams,
    IReadOnlyList<string> PendingConsentDocs,
    IReadOnlyList<Guid> TicketEventIds,
    IReadOnlyList<UpcomingShiftEntry> UpcomingShifts)
{
    public LocalDate Today { get; init; }

    public EventSettingsInfo? CurrentEvent { get; init; }
}
