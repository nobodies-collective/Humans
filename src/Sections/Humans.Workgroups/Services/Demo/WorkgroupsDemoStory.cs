using Humans.Base.Demo;
using Humans.Base.Interfaces;
using Humans.Users.Contracts;
using Humans.Workgroups.Domain;
using NodaTime;

namespace Humans.Workgroups.Services.Demo;

/// <summary>
/// Thirteen groups that between them fill the register: five active (a busy one with a budget, one with a Board answer
/// of every kind, one gone quiet, a sensitive one and one without a coordinator), three waiting for the Board and five
/// in the archive, one per way a group ends.
/// </summary>
/// <remarks>
/// No group has a Drive folder or an email group: Google claims both from the register, and a host that later turns
/// its sync on would try to make them for real.
/// </remarks>
internal sealed class WorkgroupsDemoStory(
    WorkgroupSeeding seeding, IUserService users, IOrgTimeZone orgTimeZone, IClock clock) : IDemoStory
{
    private const string GroupKeyPrefix = "workgroups:group:";
    private const int FirstHuman = 81;
    private const int LastHuman = 124;

    // The account Finance's story keeps for this group. An opaque number here, so nothing breaks without it.
    private const int WelcomeGuideAccount = 62999003;
    private const int FirstAidAccount = 62999011;

    private static readonly DemoStoryKey StoryKey = new("workgroups");

    public DemoStoryKey Key => StoryKey;

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var made = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var infos = await users.GetUserInfosAsync(made.Values, ct);
        var crowd = new Dictionary<int, UserInfo>();
        for (var n = FirstHuman; n <= LastHuman; n++)
            if (made.TryGetValue(DemoCast.HumanKey(n), out var userId) && infos.TryGetValue(userId, out var info))
                crowd[n] = info;
        if (crowd.Count < LastHuman - FirstHuman + 1)
        {
            world.Report("workgroups: some of the cast is missing, so no workgroups.");
            return;
        }

        foreach (var (slug, fill) in Groups)
            await world.EnsureAsync(
                GroupKeyPrefix + slug,
                (id, token) => seeding.ExistsAsync(id, token),
                async (id, token) =>
                {
                    var group = new DemoWorkgroup(id, clock.GetCurrentInstant(), orgTimeZone.Zone, crowd, world.ActorUserId);
                    fill(group);
                    await seeding.AddAsync(group.Entity, world.ActorUserId, token);
                    return id;
                },
                ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, groupId) in await world.MadeAsync(GroupKeyPrefix, ct))
        {
            await seeding.EndAsync(groupId, "The demo world was reset.", world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private static readonly IReadOnlyList<(string Slug, Action<DemoWorkgroup> Fill)> Groups =
    [
        ("welcome-guide", WelcomeGuide),
        ("statutes", StatutesReview),
        ("water", WaterOnSite),
        ("conduct", ConductCases),
        ("meetup", WinterMeetup),
        ("tool-library", ToolLibrary),
        ("quiet-hours", QuietHours),
        ("translation", AssemblyTranslation),
        ("fuel", FuelPool),
        ("shop", FairShop),
        ("first-aid", FirstAidKits),
        ("radio", NightRadio),
        ("photos", PhotoArchive),
    ];

    private static void WelcomeGuide(DemoWorkgroup g)
    {
        g.Apply("Welcome guide",
            "New people ask the same twenty questions every year. We write **one short guide** that answers them, in every language we speak.",
            "a printed and online guide for first-timers", WorkgroupDeliverableKind.Report, WorkgroupAudience.Community,
            targetDaysAgo: -45, appliedDaysAgo: 74, applicant: 81);
        g.Member(82, 74, WorkgroupMemberRole.Coordinator);
        g.Entity.DiscordChannelUrl = "https://discord.example.org/welcome-guide";
        g.Register(68);
        g.Budget(1500m, WelcomeGuideAccount, 60);

        foreach (var (human, joined) in new[] { (83, 66), (84, 61), (85, 58), (86, 40), (87, 12) })
        {
            g.Member(human, joined);
            g.Log(WorkgroupLogKind.MemberJoined, joined, g.Name(human));
        }
        g.Member(91, 66, leftDaysAgo: 21);
        g.Log(WorkgroupLogKind.MemberLeft, 21, g.Name(91));
        g.Member(88, 3, isPending: true);
        g.Member(89, 1, isPending: true);

        g.Log(WorkgroupLogKind.CoordinatorChanged, 57, $"{g.Name(81)}, {g.Name(82)}", 81);
        g.Log(WorkgroupLogKind.ScopeChanged, 44, "The guide also covers people who arrive by bicycle, so it is due two weeks later.", 82);
        g.Log(WorkgroupLogKind.Disclosure, 38, "My sister runs the print shop that gave us the cheapest quote. I stay out of that decision.", 84, "Print shop");
        g.Log(WorkgroupLogKind.StatusRequested, 30, "Will the guide be ready before tickets go on sale?").AuthorUserId = g.BoardUserId;
        g.Log(WorkgroupLogKind.Update, 27,
            "Chapter 1 and 2 are written. Chapter 3 waits for the packing list.\n\n- Two people translate into Catalan and Dutch\n- We still need somebody for Italian",
            81, "Two chapters done");
        g.Log(WorkgroupLogKind.Note, 9, "The photos from last year are in the shared folder, sorted by day.", 85);

        var kickoff = g.Meeting("Kick-off", g.Day(63), 81, "Community space, Valencia", isPublic: true,
            description: "Who does what, and which questions we answer first.");
        g.Log(WorkgroupLogKind.MeetingNotes, 63, "Everybody picked a chapter. We keep every answer under 100 words.", 82, "Kick-off notes", kickoff.Id);
        var weekly = g.Meeting("Weekly call", g.Day(40).With(DateAdjusters.PreviousOrSame(IsoDayOfWeek.Tuesday)), 82, "Online",
            "https://meet.example.org/welcome-guide", isPublic: true, weekly: true, description: "Chapters first, then questions.");
        g.Log(WorkgroupLogKind.MeetingNotes, g.DaysSince(IsoDayOfWeek.Tuesday), "Chapter 1 is open for comments until next week. Print price agreed.", 82, "Weekly call", weekly.Id);
        g.Meeting("Visit to the print shop", g.Day(-11), 84, "Calle Ejemplo 12, Zaragoza", description: "Paper samples. Members only, the room is small.");

        var first = g.Draft("Chapter 1: before you arrive", 25, 83,
            "## Before you arrive\n\nBring water, a light and something to share.\n\n1. Read the site map\n2. Tell somebody when you will arrive\n3. Come to the welcome tent first");
        g.Publish(first, 8);
        g.OpenComments(first, 6, -8, "Wording", "Missing", "Order");
        g.Comment(first, "Wording", 92, 5, "\"Something to share\" sounds like a gift shop. Say that it can be a song.", WorkgroupCommentDisposition.Incorporated, "Changed, thank you.", 83);
        g.Comment(first, "Wording", 93, 4, "Please say how much water.");
        g.Comment(first, "Missing", 94, 4, "Nothing about arriving at night.", WorkgroupCommentDisposition.Accepted, "We add a line about the night gate.", 81);
        g.Comment(first, "Missing", 95, 3, "Add the full bus timetable.", WorkgroupCommentDisposition.Rejected, "It changes too often for print. We link to it.", 81);
        g.Comment(first, "Order", 96, 3, "Put the map first.", WorkgroupCommentDisposition.Noted, "We try both orders on five new people.", 82);
        var hidden = g.Comment(first, "Order", 97, 2, "Ask my neighbour Example Person, their number is 600 000 000.");
        hidden.HiddenAt = g.At(1);
        hidden.HiddenByUserId = g.Human(82);
        hidden.HiddenReason = "Somebody's phone number.";

        var second = g.Draft("Chapter 2: your first night", 48, 85, "## Your first night\n\nThe generator stops at two. Your torch is your best friend.");
        g.Publish(second, 41);
        g.OpenComments(second, 39, 25, "Clarity");
        g.Comment(second, "Clarity", 98, 36, "Which generator?", WorkgroupCommentDisposition.Incorporated, "The one by the kitchen. The text says so now.", 85);

        g.Draft("Chapter 3: what to pack", 10, 86, "Packing list to come. *Do not publish yet.*");
        g.Publish(g.Draft("How we work", 65, 81, "Every Tuesday at 19:00. Silence for a week means yes.", WorkgroupDocumentKind.Other), 64);
    }

    private static void StatutesReview(DemoWorkgroup g)
    {
        g.Apply("Statutes review", "The statutes still talk about faxes. We propose what to change and why.",
            "a proposal to change the statutes", WorkgroupDeliverableKind.AssemblyProposal, WorkgroupAudience.Assembly,
            targetDaysAgo: -120, appliedDaysAgo: 230, applicant: 101);
        g.Member(102, 210);
        g.Member(103, 190);
        g.Register(222);
        g.Log(WorkgroupLogKind.Update, 6, "We wait for the Board on two papers and write the last one.", 101, "Where we stand");

        Paper("What the law requires", 170, WorkgroupDisposition.Accepted, "Good work. The Board uses it as the starting point.");
        Paper("Shorter terms for the Board", 140, WorkgroupDisposition.Declined, "Two-year terms already fall short. Bring numbers from other associations and we look again.");
        Paper("Voting from abroad", 110, WorkgroupDisposition.Deferred, "We ask the lawyer first and answer in spring.");
        Paper("Report on the first year", 95, WorkgroupDisposition.Noted, "Thank you, filed with the minutes.", WorkgroupDocumentKind.AnnualReport);
        Paper("Honorary members", 66);

        void Paper(
            string title, int deliveredDaysAgo, WorkgroupDisposition? answer = null, string? note = null,
            WorkgroupDocumentKind kind = WorkgroupDocumentKind.Deliverable)
        {
            var paper = g.Draft(title, deliveredDaysAgo + 20, 102, $"## {title}\n\nWhat we propose, what it costs and what we decided against.", kind);
            g.Publish(paper, deliveredDaysAgo + 10);
            g.Deliver(paper, deliveredDaysAgo);
            if (answer is { } disposition) g.BoardAnswer(paper, deliveredDaysAgo - 14, disposition, note!);
        }
    }

    private static void WaterOnSite(DemoWorkgroup g)
    {
        g.Apply("Water on site", "Where the water comes from, who carries it and what happens when a tank is empty.",
            "a plan for water during the build", WorkgroupDeliverableKind.DecisionBrief, WorkgroupAudience.Board,
            targetDaysAgo: null, appliedDaysAgo: 130, applicant: 104);
        g.Member(106, 118);
        g.Register(121);
        g.Log(WorkgroupLogKind.Update, 41, "We measured both wells. The second one is dry in August.", 104);
    }

    private static void ConductCases(DemoWorkgroup g)
    {
        g.Apply("Conduct cases review", "We read how past complaints were handled and say what should change.",
            "a recommendation on how to handle complaints", WorkgroupDeliverableKind.Recommendation, WorkgroupAudience.Board,
            targetDaysAgo: -30, appliedDaysAgo: 55, applicant: 107);
        g.Entity.IsSensitive = true;
        g.Member(108, 55, WorkgroupMemberRole.Coordinator);
        g.Member(109, 50);
        g.Register(52);
        g.Meeting("Case reading", g.Day(-4), 107, "Online", "https://meet.example.org/conduct");
        g.Log(WorkgroupLogKind.Update, 14, "Seven of twelve cases read. Names stay out of our notes.", 107);
        g.Draft("What we found so far", 13, 108, "Most complaints waited too long for a first answer.");
    }

    private static void WinterMeetup(DemoWorkgroup g)
    {
        g.Apply("Winter meetup", "One warm evening in January, with soup.", "the winter meetup", WorkgroupDeliverableKind.Event,
            WorkgroupAudience.Community, targetDaysAgo: -26, appliedDaysAgo: 40, applicant: 111);
        // What is left when the only coordinator's account is deleted: Admins see it under Problems.
        g.Entity.Members.Clear();
        g.Entity.AppliedByUserId = null;
        g.Register(36);
        g.Member(112, 30);
        g.Member(113, 28);
        g.Log(WorkgroupLogKind.Update, 16, "The hall is booked. Who brings the big pot?", 112);
    }

    private static void ToolLibrary(DemoWorkgroup g) =>
        g.Apply("Shared tool library", "Forty people own the same drill. We want one shelf and a list.",
            "a tool library with rules people keep", WorkgroupDeliverableKind.DepartmentRegistration, WorkgroupAudience.Board,
            targetDaysAgo: -150, appliedDaysAgo: 3, applicant: 114);

    private static void QuietHours(DemoWorkgroup g)
    {
        g.Apply("Quiet hours trial", "Try quiet hours in two barrios and ask people afterwards.", "a report on the trial",
            WorkgroupDeliverableKind.Consultation, WorkgroupAudience.Community, targetDaysAgo: -90, appliedDaysAgo: 19, applicant: 115);
        g.Member(116, 19, WorkgroupMemberRole.Coordinator);
    }

    private static void AssemblyTranslation(DemoWorkgroup g)
    {
        g.Apply("Live translation at assemblies", "So nobody votes on something they did not understand.",
            "a draft policy on languages at assemblies", WorkgroupDeliverableKind.DraftPolicy, WorkgroupAudience.Assembly,
            targetDaysAgo: -75, appliedDaysAgo: 9, applicant: 117);
        g.Entity.Status = WorkgroupStatus.Referred;
        g.Log(WorkgroupLogKind.Referred, 5, "It overlaps with the statutes review, so the whole Board should look.");
    }

    private static void FuelPool(DemoWorkgroup g)
    {
        g.Apply("Fuel sharing pool", "Buy fuel together and split the bill.", "a shared fuel account", WorkgroupDeliverableKind.Other,
            WorkgroupAudience.Community, targetDaysAgo: 20, appliedDaysAgo: 160, applicant: 118);
        g.End(WorkgroupStatus.Refused, WorkgroupLogKind.Refused, 150,
            "The association cannot hold money for private cars. Rideshare already does the splitting.");
    }

    private static void FairShop(DemoWorkgroup g)
    {
        g.Apply("Fair shop", "Sell shirts and mugs to pay for art.", "a shop that pays for itself", WorkgroupDeliverableKind.Other,
            WorkgroupAudience.Board, targetDaysAgo: 60, appliedDaysAgo: 260, applicant: 119);
        g.Register(250);
        g.End(WorkgroupStatus.Withdrawn, WorkgroupLogKind.Withdrawn, 180,
            "The group sold shirts under another name. Registration is withdrawn until the Assembly decides about sales.");
    }

    private static void FirstAidKits(DemoWorkgroup g)
    {
        g.Apply("First-aid kits", "Every barrio has a kit, and somebody who knows what is in it.", "a list of what goes in a kit",
            WorkgroupDeliverableKind.ResolutionProposal, WorkgroupAudience.Board, targetDaysAgo: 80, appliedDaysAgo: 240, applicant: 121);
        g.Member(122, 230);
        g.Register(233);
        g.Budget(320.50m, FirstAidAccount, 225);
        var list = g.Draft("What goes in a kit", 130, 121, "- Bandages\n- Saline\n- A card with the emergency numbers");
        g.Publish(list, 120);
        g.Deliver(list, 100);
        g.BoardAnswer(list, 92, WorkgroupDisposition.Accepted, "Accepted. Production buys them.");
        g.End(WorkgroupStatus.Dormant, WorkgroupLogKind.Ended, 90, reasons: null, WorkgroupDormantReason.Delivered, by: 121);
    }

    private static void NightRadio(DemoWorkgroup g)
    {
        g.Apply("Late-night radio", "A small radio for the people who cannot sleep.", "a radio station for one week",
            WorkgroupDeliverableKind.Event, WorkgroupAudience.Community, targetDaysAgo: 120, appliedDaysAgo: 300, applicant: 123);
        g.Register(290);
        g.End(WorkgroupStatus.Dormant, WorkgroupLogKind.Ended, 200, reasons: null, WorkgroupDormantReason.Abandoned, by: 123);
    }

    private static void PhotoArchive(DemoWorkgroup g)
    {
        g.Apply("Photo archive", "Ten years of photos on ten people's laptops.", "one archive everybody can search",
            WorkgroupDeliverableKind.Report, WorkgroupAudience.Community, targetDaysAgo: 150, appliedDaysAgo: 400, applicant: 124);
        g.Register(390);
        // Minutes typed into the meeting itself, from before history entries had meeting notes.
        g.Meeting("Sorting evening", g.Day(370), 124, "Online").Minutes = "We sorted 2019. Nine years to go.";
        g.End(WorkgroupStatus.Dormant, WorkgroupLogKind.Ended, 230,
            "No answer since the first meeting, also not to two reminders.", WorkgroupDormantReason.Quiet);
    }
}
