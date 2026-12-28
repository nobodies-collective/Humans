using System.Globalization;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;
using Humans.Teams.Contracts;
using AwesomeAssertions;
using Humans.Agent.Services;
using NodaTime;
using Humans.Agent.Models;

using Humans.Shifts.Contracts;
namespace Humans.Agent.Tests;

public class AgentPromptAssemblerTests
{
    [HumansFact]
    public void BuildUserContextTail_Header_HasNameWithLocale()
    {
        var snapshot = new AgentUserContext(
            DisplayName: "Felipe García",
            PreferredLocale: "es",
            Tier: "Volunteer",
            AccountState: UserState.Active,
            SystemRoles: [("TeamsAdmin", "2027-12-31"), ("Board", "2027-06-30")],
            Teams:
            [
                new TeamMembership("Volunteers", TeamMemberRole.Member),
                new TeamMembership("Tech", TeamMemberRole.Coordinator),
            ],
            PendingConsentDocs: ["Privacy Policy", "Code of Conduct"],
            TicketEventIds: [],
            UpcomingShifts: []);

        var assembler = new AgentPromptAssembler();
        var tail = assembler.BuildUserContextTail(snapshot);

        tail.Should().Contain("Felipe García");
        tail.Should().Contain("Locale: es");
        tail.Should().Contain(string.Join(Environment.NewLine,
            "Roles:", "  - Board (expires 2027-06-30)", "  - TeamsAdmin (expires 2027-12-31)"));
        tail.Should().Contain("Pending consents: Code of Conduct, Privacy Policy");
    }

    [HumansFact]
    public void BuildUserContextTail_Teams_RenderRolePerTeam()
    {
        var snapshot = new AgentUserContext(
            DisplayName: "Volunteer",
            PreferredLocale: "es",
            Tier: "Volunteer",
            AccountState: UserState.Active,
            SystemRoles: [],
            Teams:
            [
                new TeamMembership("Build", TeamMemberRole.Coordinator),
                new TeamMembership("Cantina", TeamMemberRole.Member),
            ],
            PendingConsentDocs: [],
            TicketEventIds: [],
            UpcomingShifts: []);

        var assembler = new AgentPromptAssembler();
        var tail = assembler.BuildUserContextTail(snapshot);

        tail.Should().Contain("Build (Coordinator)");
        tail.Should().Contain("Cantina (Member)");
    }

    [HumansFact]
    public void BuildUserContextTail_ShiftBlock_RendersDateRange()
    {
        var blockKey = Guid.NewGuid();
        var snapshot = MakeSnapshot(
            new UpcomingShiftEntry(
                Key: blockKey,
                Label: "Cantina build",
                StartDate: new LocalDate(2026, 7, 1),
                EndDate: new LocalDate(2026, 7, 7),
                DayCount: 7,
                Status: SignupStatus.Confirmed));

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("UpcomingShifts:");
        tail.Should().Contain("2026-07-01 to 2026-07-07");
        tail.Should().Contain("Cantina build");
        tail.Should().Contain("(Confirmed, 7 days)");
    }

    [HumansFact]
    public void BuildUserContextTail_SingleShift_RendersSingleDate()
    {
        var snapshot = MakeSnapshot(
            new UpcomingShiftEntry(
                Key: Guid.NewGuid(),
                Label: "Setup crew",
                StartDate: new LocalDate(2026, 7, 15),
                EndDate: new LocalDate(2026, 7, 15),
                DayCount: 1,
                Status: SignupStatus.Pending));

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("2026-07-15 — Setup crew (Pending)");
        // Singletons must NOT include "(Pending, 1 days)" — only the block path renders day count.
        tail.Should().NotContain("1 days");
    }

    [HumansFact]
    public void BuildUserContextTail_NoShifts_OmitsShiftsSection()
    {
        var snapshot = MakeSnapshot();
        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);
        tail.Should().NotContain("UpcomingShifts");
    }

    [HumansFact]
    public void BuildUserContextTail_Shifts_AreSortedByStart()
    {
        // Service layer returns unsorted; the rendering layer is responsible for display order.
        var snapshot = MakeSnapshot(
            new UpcomingShiftEntry(Guid.NewGuid(), "Later", new LocalDate(2026, 7, 15), new LocalDate(2026, 7, 15), 1, SignupStatus.Confirmed),
            new UpcomingShiftEntry(Guid.NewGuid(), "Earlier", new LocalDate(2026, 7, 1), new LocalDate(2026, 7, 1), 1, SignupStatus.Confirmed));

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        var earlierIdx = tail.IndexOf("Earlier", StringComparison.Ordinal);
        var laterIdx = tail.IndexOf("Later", StringComparison.Ordinal);
        earlierIdx.Should().BeGreaterThan(0);
        laterIdx.Should().BeGreaterThan(earlierIdx);
    }

    [HumansFact]
    public void BuildUserContextTail_Teams_AreSortedAlphabetically()
    {
        var snapshot = new AgentUserContext(
            DisplayName: "Test",
            PreferredLocale: "es",
            Tier: "Volunteer",
            AccountState: UserState.Active,
            SystemRoles: [],
            Teams:
            [
                new TeamMembership("Zebra", TeamMemberRole.Member),
                new TeamMembership("Apple", TeamMemberRole.Coordinator),
            ],
            PendingConsentDocs: [],
            TicketEventIds: [],
            UpcomingShifts: []);

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        var appleIdx = tail.IndexOf("Apple", StringComparison.Ordinal);
        var zebraIdx = tail.IndexOf("Zebra", StringComparison.Ordinal);
        appleIdx.Should().BeGreaterThan(0);
        zebraIdx.Should().BeGreaterThan(appleIdx);
    }

    [HumansFact]
    public void BuildUserContextTail_Shift_RendersShiftKey()
    {
        var key = Guid.NewGuid();
        var snapshot = MakeSnapshot(
            new UpcomingShiftEntry(key, "Setup crew", new LocalDate(2026, 7, 15), new LocalDate(2026, 7, 15), 1, SignupStatus.Pending));

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain($"[{key}]");
    }

    [HumansFact]
    public void BuildUserContextTail_ManyShifts_AddsOverflowMarker()
    {
        var entries = Enumerable.Range(0, 12)
            .Select(i => new UpcomingShiftEntry(
                Key: Guid.NewGuid(),
                Label: "Rota " + i.ToString(CultureInfo.InvariantCulture),
                StartDate: new LocalDate(2026, 7, 1).PlusDays(i),
                EndDate: new LocalDate(2026, 7, 1).PlusDays(i),
                DayCount: 1,
                Status: SignupStatus.Confirmed))
            .ToArray();

        var snapshot = MakeSnapshot(entries);

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("Rota 0");
        tail.Should().Contain("Rota 9");
        tail.Should().NotContain("Rota 10");
        tail.Should().NotContain("Rota 11");
        tail.Should().Contain("+2 more");
    }

    [HumansFact]
    public void BuildUserContextTail_CurrentEvent_StatesItsDates()
    {
        var ev = MakeEvent();
        var snapshot = MakeSnapshot() with { Today = new LocalDate(2027, 3, 2), CurrentEvent = ev, TicketEventIds = [ev.Id] };

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("Today: 2027-03-02");
        tail.Should().Contain("CurrentEvent: Elsewhere 2027 — build starts 2027-06-12, gates open 2027-07-06, last event day 2027-07-12, strike ends 2027-07-15");
        tail.Should().Contain("TicketForCurrentEvent: yes");
    }

    [HumansFact]
    public void BuildUserContextTail_EarlierEventTicket_DoesNotCount()
    {
        var snapshot = MakeSnapshot() with { CurrentEvent = MakeEvent(), TicketEventIds = [Guid.NewGuid()] };

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("TicketForCurrentEvent: none known");
    }

    [HumansFact]
    public void BuildUserContextTail_OffSeason_SaysEventIsOver()
    {
        var snapshot = MakeSnapshot() with { CurrentEvent = MakeEvent() with { IsOffSeason = true } };

        var tail = new AgentPromptAssembler().BuildUserContextTail(snapshot);

        tail.Should().Contain("this event is over");
    }

    [HumansFact]
    public void BuildUserContextTail_NoEvent_MakesNoTicketClaim()
    {
        var tail = new AgentPromptAssembler().BuildUserContextTail(MakeSnapshot());

        tail.Should().Contain("CurrentEvent: none");
        tail.Should().NotContain("TicketForCurrentEvent");
    }

    private static EventSettingsInfo MakeEvent() => new(
        Id: Guid.NewGuid(),
        EventName: "Elsewhere 2027",
        Year: 2027,
        TimeZoneId: "Europe/Madrid",
        GateOpeningDate: new LocalDate(2027, 7, 6),
        BuildStartOffset: -24,
        EventEndOffset: 6,
        StrikeEndOffset: 9,
        EarlyEntryCapacity: new Dictionary<int, int>(),
        BarriosEarlyEntryAllocation: null,
        EarlyEntryClose: null);

    private static AgentUserContext MakeSnapshot(params UpcomingShiftEntry[] upcoming) =>
        new(
            DisplayName: "Test",
            PreferredLocale: "es",
            Tier: "Volunteer",
            AccountState: UserState.Active,
            SystemRoles: [],
            Teams: [],
            PendingConsentDocs: [],
            TicketEventIds: [],
            UpcomingShifts: upcoming);
}
