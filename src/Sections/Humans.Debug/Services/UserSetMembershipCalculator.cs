using Humans.Base.Constants;
using Humans.Camps.Contracts;
using Humans.Email.Contracts;
using Humans.Settings.Contracts;
using Humans.Shifts.Contracts;
using Humans.Teams.Contracts;
using Humans.Tickets.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Debug.Services;

internal sealed record CommunityEvent(
    EventSettingsInfo Settings,
    IReadOnlyDictionary<Guid, ShiftUserSummary> Shifts,
    IReadOnlySet<Guid> OnTasks,
    IReadOnlyList<CampInfo> Camps);

internal sealed record CommunityGroup(
    string Name, int Count, int Volunteers, int OnTeams, int Recent, int InBarrio,
    int Holders, int Buyers, int Confirmed, int Pending, int Declined, int Committed, int OptedIn)
{
    public int SignedUp => Confirmed + Pending;
}

internal sealed record RosterSlice(string Label, int Count);
internal sealed record RosterBreakdown(string Label, IReadOnlyList<RosterSlice> Slices);

internal sealed record UserSetMembership(
    string? EventName, CommunityGroup Accounts, CommunityGroup Roster, CommunityGroup Contacts,
    CommunityGroup Open, IReadOnlyList<CommunityGroup> Groups, IReadOnlyList<RosterBreakdown> Breakdowns,
    IReadOnlyList<RosterSlice> Languages, int Helping, int Barrios, int BarriosWithShifts,
    LocalDate Today, int[] AccountsByDay, int[] OrdersByDay);

internal static class UserSetMembershipCalculator
{
    // One surviving account per person, including imported contacts without a profile.
    private sealed record Person(
        UserInfo User, bool Volunteer, bool OnTeam, bool Contact, bool OptedIn, bool Recent,
        bool Holder, bool Buyer, bool Declined, bool KnownAbsent, bool Confirmed, bool Pending,
        bool InBarrio, bool OnTask, bool EverTicketed)
    {
        public bool SignedUp => Confirmed || Pending;
        public bool Helping => SignedUp || OnTask;
        public bool Committed => Holder || SignedUp;
        public bool Open => Contact && !Committed && !KnownAbsent && !Buyer;
    }

    public static UserSetMembership Build(
        IReadOnlyCollection<UserInfo> users,
        IReadOnlyDictionary<Guid, TeamInfo> teams,
        IReadOnlyDictionary<Guid, CommunicationPreferenceSnapshot> marketing,
        IReadOnlyList<EventParticipationInfo> participation,
        IReadOnlyList<TicketOrderInfo> orders,
        CommunityEvent? current,
        Instant now)
    {
        var rosterIds = teams.GetValueOrDefault(SystemTeamIds.Volunteers)?.Members
            .Select(m => m.UserId).ToHashSet() ?? [];
        var teamsByPerson = teams.Values.Where(t => t.IsActive && !t.IsSystemTeam)
            .SelectMany(t => t.Members).Select(m => m.UserId).ToHashSet();
        var paid = orders.Where(o => o.PaymentStatus == TicketPaymentStatus.Paid).ToList();
        var everTicketed = participation.Where(p => p.HasTicket).Select(p => p.UserId)
            .Concat(paid.Select(o => o.MatchedUserId).OfType<Guid>()).ToHashSet();
        var currentOrders = current is null ? [] : paid.Where(o => o.IsCurrentEvent).ToList();
        var buyers = currentOrders.Where(o => o.TotalAmount > 0 && o.MatchedUserId.HasValue)
            .Select(o => o.MatchedUserId!.Value).ToHashSet();
        var currentParticipation = participation
            .Where(p => current is not null && p.EventSettingsId == current.Settings.Id).ToLookup(p => p.UserId);
        var barrios = current?.Camps.Select(c => c.GetSeasonForEvent(current.Settings.Id))
            .OfType<CampSeasonInfo>().Where(s => s.IsPublic).Select(s => s.ActiveMembers).ToList() ?? [];
        var inBarrio = barrios.SelectMany(m => m).Select(m => m.UserId).ToHashSet();
        var recent = now - Duration.FromDays(30);
        var people = new List<Person>();
        foreach (var u in users.Where(u => !u.IsFake && !u.IsTombstone && !u.IsDeletionPending && u.State != UserState.DeletePending))
        {
            var records = currentParticipation[u.Id].ToList();
            var shifts = current?.Shifts.GetValueOrDefault(u.Id)?.Signups
                .Where(s => s.EventSettingsId == current.Settings.Id).ToList() ?? [];
            var confirmed = shifts.Any(s => s.Status == SignupStatus.Confirmed);
            var absent = records.Any(p => p.Status is ParticipationStatus.NotAttending or ParticipationStatus.NoShow);
            var contact = !string.IsNullOrWhiteSpace(u.Email);
            people.Add(new Person(u,
                Volunteer: u.State == UserState.Active && rosterIds.Contains(u.Id),
                OnTeam: teamsByPerson.Contains(u.Id),
                Contact: contact,
                OptedIn: contact && marketing.GetValueOrDefault(u.Id) is { OptedOut: false },
                Recent: u.LastSignInAt >= recent,
                Holder: records.Any(p => p.HasTicket),
                Buyer: buyers.Contains(u.Id),
                Declined: records.Any(p => p is { Status: ParticipationStatus.NotAttending, Source: ParticipationSource.UserDeclared }),
                KnownAbsent: absent,
                Confirmed: confirmed,
                Pending: !confirmed && shifts.Any(s => s.Status == SignupStatus.Pending),
                InBarrio: inBarrio.Contains(u.Id),
                OnTask: current?.OnTasks.Contains(u.Id) ?? false,
                EverTicketed: everTicketed.Contains(u.Id) || u.ContactSource == ContactSource.TicketTailor));
        }

        var volunteers = people.Where(p => p.Volunteer).ToList();
        var confirmedIds = people.Where(p => p.Confirmed).Select(p => p.User.Id).ToHashSet();
        var today = now.InUtc().Date;
        var start = today.PlusDays(-28).AtMidnight().InUtc().ToInstant();
        var end = today.AtMidnight().InUtc().ToInstant();
        var roster = Summarize("Volunteers", volunteers);
        var contacts = Summarize("Known contacts", people.Where(p => p.Contact));
        var open = Summarize("No event signal", people.Where(p => p.Open));
        List<CommunityGroup> groups = [roster, contacts, Summarize("Team members", people.Where(p => p.OnTeam))];
        if (current is not null)
        {
            groups.Add(Summarize("Ticket holders", people.Where(p => p.Holder)));
            groups.Add(Summarize("Ticket buyers", people.Where(p => p.Buyer)));
            groups.Add(Summarize("People with shifts", people.Where(p => p.SignedUp)));
            groups.Add(Summarize("Said they aren’t coming", people.Where(p => p.Declined)));
            groups.Add(Summarize("Other recorded absence", people.Where(p => p.KnownAbsent && !p.Declined && !p.Holder)));
            groups.Add(Summarize("Attendance unknown", people.Where(p => !p.KnownAbsent && !p.Holder)));
            groups.Add(open);
        }
        groups.Add(Summarize("New accounts · 28 days", people.Where(p => p.User.CreatedAt >= start && p.User.CreatedAt < end)));
        return new UserSetMembership(current?.Settings.EventName, Summarize("All accounts", people),
            roster, contacts, open, groups, Breakdowns(people, current is not null),
            [.. volunteers.GroupBy(p => p.User.PreferredLanguage, StringComparer.Ordinal)
                .Select(g => new RosterSlice(g.Key, g.Count())).OrderByDescending(l => l.Count)],
            people.Count(p => p.Helping), barrios.Count, barrios.Count(members => members.Any(m => confirmedIds.Contains(m.UserId))),
            today, Daily(people.Select(p => p.User.CreatedAt), start), Daily(currentOrders.Select(o => o.PurchasedAt), start));
    }

    private static int[] Daily(IEnumerable<Instant> dates, Instant start)
    {
        var counts = new int[28];
        foreach (var at in dates)
        {
            var day = (at - start).Days;
            if (at >= start && day < counts.Length)
                counts[day]++;
        }
        return counts;
    }

    private static CommunityGroup Summarize(string name, IEnumerable<Person> source)
    {
        var people = source.ToList();
        return new CommunityGroup(name, people.Count, people.Count(p => p.Volunteer), people.Count(p => p.OnTeam),
            people.Count(p => p.Recent), people.Count(p => p.InBarrio), people.Count(p => p.Holder),
            people.Count(p => p.Buyer), people.Count(p => p.Confirmed), people.Count(p => p.Pending),
            people.Count(p => p.Declined), people.Count(p => p.Committed), people.Count(p => p.OptedIn));
    }

    // Every person lands in exactly one slice of a breakdown; the last slice is the one to shrink.
    private static List<RosterBreakdown> Breakdowns(List<Person> people, bool inSeason)
    {
        RosterSlice Slice(string label, Func<Person, bool> predicate) => new(label, people.Count(predicate));
        bool Bare(Person p) => p.User.State == UserState.Bare;
        bool MailingList(Person p) => p.User.ContactSource == ContactSource.MailerLite;
        var accountType = new RosterBreakdown("Account type", [
            Slice("Full users", p => p.User.State == UserState.Active),
            Slice("Ticket, no profile yet", p => Bare(p) && p.EverTicketed),
            Slice("Mailing list only", p => Bare(p) && !p.EverTicketed && MailingList(p)),
            Slice("Suspended or rejected", p => p.User.State is UserState.Suspended or UserState.AdminSuspended or UserState.Rejected),
            Slice("Unfinished signup", p => Bare(p) && !p.EverTicketed && !MailingList(p))]);
        if (!inSeason)
            return [accountType];

        return [accountType, new("Participation", [
            Slice("Shift and task", p => p.SignedUp && p.OnTask),
            Slice("Shift, no task", p => p.SignedUp && !p.OnTask),
            Slice("Task, no shift", p => !p.SignedUp && p.OnTask),
            Slice("Team only", p => !p.Helping && p.OnTeam),
            Slice("Ticket only", p => !p.Helping && !p.OnTeam && p.Holder),
            Slice("None of these", p => !p.Helping && !p.OnTeam && !p.Holder)])];
    }
}
