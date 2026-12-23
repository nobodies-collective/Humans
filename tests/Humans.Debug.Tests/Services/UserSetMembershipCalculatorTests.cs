using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Base.Enums;
using Humans.Debug.Services;
using Humans.Email.Contracts;
using Humans.Settings.Contracts;
using Humans.Shifts.Contracts;
using Humans.Teams.Contracts;
using Humans.Tickets.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Debug.Tests.Services;

public sealed class UserSetMembershipCalculatorTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 8, 1, 0, 30);
    private static readonly EventSettingsInfo Event = new(
        Id: Guid.NewGuid(), EventName: "Elsewhere", Year: 2026, TimeZoneId: "Europe/Madrid",
        GateOpeningDate: new LocalDate(2026, 7, 1), BuildStartOffset: -7, EventEndOffset: 5, StrikeEndOffset: 8,
        EarlyEntryCapacity: new Dictionary<int, int>(), BarriosEarlyEntryAllocation: null, EarlyEntryClose: null);

    [HumansFact]
    public void Build_IneligibleAccounts_ExcludeContacts()
    {
        var imported = Person() with { Profile = null, State = UserState.Bare, ContactSource = ContactSource.MailerLite };
        var noEmail = Person() with { UserEmails = [] };
        var result = Build([
            imported, noEmail,
            Person() with { IsFake = true },
            Person() with { State = UserState.Merged },
            Person() with { State = UserState.Deleted },
            Person() with { State = UserState.DeletePending },
            Person() with { DeletionRequestedAt = Now },
        ], ActiveEvent());

        result.Accounts.Count.Should().Be(2);
        result.Contacts.Count.Should().Be(1);
        result.Contacts.Volunteers.Should().Be(0);
        result.Open.Count.Should().Be(1);
    }

    [HumansFact]
    public void Build_MarketingPreferences_RequireExplicitOptIn()
    {
        var optedIn = Person();
        var optedOut = Person();
        var unspecified = Person();
        var noEmail = Person() with { UserEmails = [] };
        var result = Build([optedIn, optedOut, unspecified, noEmail], ActiveEvent(), marketing: new()
        {
            [optedIn.Id] = Marketing(optedOut: false),
            [optedOut.Id] = Marketing(optedOut: true),
            [noEmail.Id] = Marketing(optedOut: false),
        });

        result.Contacts.Count.Should().Be(3);
        result.Contacts.OptedIn.Should().Be(1);
        result.Open.Count.Should().Be(3);
        result.Open.OptedIn.Should().Be(1);
    }

    [HumansFact]
    public void Build_AttendanceStatuses_SeparateExplicitDeclinesFromOtherAbsence()
    {
        var declared = Person();
        var backfilled = Person();
        var noShow = Person();
        var unknown = Person();
        var result = Build([declared, backfilled, noShow, unknown], ActiveEvent(), participation: [
            Participation(declared, ParticipationStatus.NotAttending, ParticipationSource.UserDeclared),
            Participation(backfilled, ParticipationStatus.NotAttending, ParticipationSource.AdminBackfill),
            Participation(noShow, ParticipationStatus.NoShow),
        ]);

        result.Contacts.Declined.Should().Be(1);
        result.Contacts.Holders.Should().Be(0);
        result.Groups.Single(g => string.Equals(g.Name, "Other recorded absence", StringComparison.Ordinal)).Count.Should().Be(2);
        result.Groups.Single(g => string.Equals(g.Name, "Attendance unknown", StringComparison.Ordinal)).Count.Should().Be(1);
        result.Open.Count.Should().Be(1);
    }

    [HumansFact]
    public void Build_PaidOrders_CountBuyersSeparatelyFromHolders()
    {
        var buyer = Person();
        var holder = Person();
        var complimentary = Person();
        var refunded = Person();
        var previousBuyer = Person();
        var result = Build([buyer, holder, complimentary, refunded, previousBuyer], ActiveEvent(),
            participation: [Participation(holder, ParticipationStatus.Attended)],
            orders: [
                Order(buyer),
                Order(buyer),
                Order(complimentary) with { TotalAmount = 0 },
                Order(refunded) with { PaymentStatus = TicketPaymentStatus.Refunded },
                Order(previousBuyer) with { IsCurrentEvent = false },
            ]);

        var buyers = result.Groups.Single(group => string.Equals(group.Name, "Ticket buyers", StringComparison.Ordinal));
        buyers.Count.Should().Be(1);
        buyers.Holders.Should().Be(0);
        var holders = result.Groups.Single(group => string.Equals(group.Name, "Ticket holders", StringComparison.Ordinal));
        holders.Count.Should().Be(1);
        holders.Buyers.Should().Be(0);
        result.Open.Count.Should().Be(3);
    }

    [HumansFact]
    public void Build_DifferentEventIds_IgnoreOtherEvents()
    {
        var person = Person();
        var anotherEvent = Guid.NewGuid();
        var result = Build([person], ActiveEvent(
            shifts: new() { [person.Id] = Signups(Signup(SignupStatus.Confirmed) with { EventSettingsId = anotherEvent }) }),
            participation: [
                Participation(person, ParticipationStatus.Ticketed) with { EventSettingsId = anotherEvent },
                Participation(person, ParticipationStatus.NotAttending, ParticipationSource.UserDeclared)
                    with { EventSettingsId = anotherEvent, },
            ]);

        result.Open.Count.Should().Be(1);
        result.Contacts.Holders.Should().Be(0);
        result.Contacts.Declined.Should().Be(0);
        result.Contacts.SignedUp.Should().Be(0);
    }

    [HumansFact]
    public void Build_MultipleCommitments_CountPeopleOnce()
    {
        var confirmed = Person();
        var pending = Person();
        var cancelled = Person();
        var result = Build([confirmed, pending, cancelled], ActiveEvent(
            shifts: new()
            {
                [confirmed.Id] = Signups(Signup(SignupStatus.Confirmed), Signup(SignupStatus.Confirmed), Signup(SignupStatus.Pending)),
                [pending.Id] = Signups(Signup(SignupStatus.Pending), Signup(SignupStatus.Pending)),
                [cancelled.Id] = Signups(Signup(SignupStatus.Cancelled), Signup(SignupStatus.Refused), Signup(SignupStatus.Bailed)),
            }),
            participation: [
                Participation(confirmed, ParticipationStatus.NotAttending, ParticipationSource.UserDeclared),
                Participation(pending, ParticipationStatus.Ticketed),
            ]);

        result.Contacts.Confirmed.Should().Be(1);
        result.Contacts.Pending.Should().Be(1);
        result.Contacts.SignedUp.Should().Be(2);
        result.Contacts.Committed.Should().Be(2);
        var declined = result.Groups.Single(group => string.Equals(group.Name, "Said they aren’t coming", StringComparison.Ordinal));
        declined.Committed.Should().Be(1);
        result.Open.Count.Should().Be(1);
    }

    [HumansFact]
    public void Build_VolunteerRoster_RequiresActiveAccountMembership()
    {
        var activeMember = Person();
        var suspendedMember = Person() with { State = UserState.Suspended };
        var activeNonMember = Person();
        var result = Build([activeMember, suspendedMember, activeNonMember], teams: [
            Team(SystemTeamIds.Volunteers, SystemTeamType.Volunteers, active: true, activeMember, suspendedMember),
        ]);

        result.Roster.Count.Should().Be(1);
        result.Contacts.Count.Should().Be(3);
        result.Contacts.Volunteers.Should().Be(1);
    }

    [HumansFact]
    public void Build_Participation_CountsEveryoneOnce()
    {
        var both = Person();
        var shift = Person();
        var task = Person();
        var team = Person();
        var ticket = Person() with { State = UserState.Bare };
        var none = Person() with { State = UserState.Bare };
        var result = Build([both, shift, task, team, ticket, none], ActiveEvent(
            shifts: new()
            {
                [both.Id] = Signups(Signup(SignupStatus.Confirmed)),
                [shift.Id] = Signups(Signup(SignupStatus.Pending)),
            },
            onTasks: [both.Id, task.Id]),
            teams: [
                Team(Guid.NewGuid(), SystemTeamType.None, active: true, shift, team),
                Team(Guid.NewGuid(), SystemTeamType.None, active: false, none),
            ],
            participation: [
                Participation(team, ParticipationStatus.Ticketed),
                Participation(ticket, ParticipationStatus.Ticketed),
            ]);

        SliceCounts(result, "Participation").Should().Equal(1, 1, 1, 1, 1, 1);
        SliceCounts(result, "Account type").Should().Equal(4, 1, 0, 0, 1);
        result.Helping.Should().Be(3);
    }

    [HumansFact]
    public void Build_OffSeason_GroupsEveryoneByAccountType()
    {
        var heldTicket = Person() with { State = UserState.Bare, ContactSource = ContactSource.MailerLite };
        var boughtTicket = Person() with { State = UserState.Bare };
        var importedTicket = Person() with { State = UserState.Bare, ContactSource = ContactSource.TicketTailor };
        var mailingList = Person() with { State = UserState.Bare, ContactSource = ContactSource.MailerLite };
        var unfinished = Person() with { State = UserState.Bare };
        var result = Build([
            Person(), Person() with { ContactSource = ContactSource.MailerLite },
            heldTicket, boughtTicket, importedTicket, mailingList, unfinished,
            Person() with { State = UserState.Suspended },
            Person() with { State = UserState.AdminSuspended },
            Person() with { State = UserState.Rejected },
            Person() with { State = UserState.Merged },
            Person() with { State = UserState.Deleted },
        ],
            participation: [Participation(heldTicket, ParticipationStatus.Attended)],
            orders: [
                Order(boughtTicket) with { IsCurrentEvent = false },
                Order(unfinished) with { PaymentStatus = TicketPaymentStatus.Refunded },
            ]);

        result.Breakdowns.Should().ContainSingle();
        SliceCounts(result, "Account type").Should().Equal(2, 3, 1, 3, 1);
        result.OrdersByDay.Sum().Should().Be(0);
    }

    [HumansFact]
    public void Build_ActivityWindow_CountsOnlyCompleteUtcDays()
    {
        var end = Now.InUtc().Date.AtMidnight().InUtc().ToInstant();
        var start = end - Duration.FromDays(28);
        var justBefore = start - Duration.FromSeconds(1);
        var lateYesterday = end - Duration.FromMinutes(1);
        var result = Build([
            Person() with { CreatedAt = justBefore },
            Person() with { CreatedAt = start },
            Person() with { CreatedAt = lateYesterday },
            Person() with { CreatedAt = end },
        ], ActiveEvent(), orders: [
            Order() with { PurchasedAt = justBefore },
            Order() with { PurchasedAt = start },
            Order() with { PurchasedAt = lateYesterday },
            Order() with { PurchasedAt = end },
            Order() with { PurchasedAt = start, IsCurrentEvent = false },
            Order() with { PurchasedAt = start, PaymentStatus = TicketPaymentStatus.Pending },
        ]);

        int[] expected = [1, .. new int[26], 1];
        result.AccountsByDay.Should().Equal(expected);
        result.OrdersByDay.Should().Equal(expected);
    }

    private static UserSetMembership Build(
        UserInfo[] users, CommunityEvent? current = null, TeamInfo[]? teams = null,
        Dictionary<Guid, CommunicationPreferenceSnapshot>? marketing = null,
        EventParticipationInfo[]? participation = null, TicketOrderInfo[]? orders = null) =>
        UserSetMembershipCalculator.Build(
            users, (teams ?? []).ToDictionary(team => team.Id), marketing ?? new(),
            participation ?? [], orders ?? [], current, Now);

    private static CommunityEvent ActiveEvent(
        Dictionary<Guid, ShiftUserSummary>? shifts = null, HashSet<Guid>? onTasks = null) =>
        new(Event, shifts ?? new(), onTasks ?? [], []);

    private static UserInfo Person()
    {
        var id = Guid.NewGuid();
        return UserFixtures.MakeUserInfo(id) with
        {
            State = UserState.Active,
            CreatedAt = UserFixtures.DefaultInstant,
            UserEmails = [new UserEmailInfo(Guid.NewGuid(), $"{id}@example.test", true, true, null, null, null, null, Now, Now)],
        };
    }

    private static TeamInfo Team(Guid id, SystemTeamType type, bool active, params UserInfo[] members) =>
        new(id, "Team", null, "team", active, type != SystemTeamType.None, type,
            false, false, false, false, UserFixtures.DefaultInstant,
            [.. members.Select(person => new TeamMemberInfo(Guid.NewGuid(), person.Id, "Member", null, TeamMemberRole.Member, Now))]);

    private static CommunicationPreferenceSnapshot Marketing(bool optedOut) =>
        new(MessageCategory.Marketing, optedOut, InboxEnabled: true, "Test", Now);

    private static EventParticipationInfo Participation(
        UserInfo person, ParticipationStatus status, ParticipationSource source = ParticipationSource.TicketSync) =>
        new(person.Id, Event.Id, Event.Year, status, source,
            DeclaredAt: source == ParticipationSource.UserDeclared ? Now : null, CheckedInAt: null);

    private static TicketOrderInfo Order(UserInfo? person = null) =>
        new(Guid.NewGuid(), null, 50, TicketPaymentStatus.Paid, Event.Id.ToString(),
            Now - Duration.FromDays(1), person?.Id, IsCurrentEvent: true, Attendees: []);

    private static ShiftSignupSummary Signup(SignupStatus status) =>
        new(Guid.NewGuid(), Guid.NewGuid(), null, status, "Rota", null, null, Guid.NewGuid(), Event.Id,
            Event.GateOpeningDate, ShiftPeriod.Event, true, LocalTime.Midnight, LocalTime.Midnight, 8,
            null, Now, Now + Duration.FromHours(8));

    private static ShiftUserSummary Signups(params ShiftSignupSummary[] signups) => new([], signups);

    private static IEnumerable<int> SliceCounts(UserSetMembership result, string label) =>
        result.Breakdowns.Single(group => string.Equals(group.Label, label, StringComparison.Ordinal)).Slices.Select(slice => slice.Count);
}
