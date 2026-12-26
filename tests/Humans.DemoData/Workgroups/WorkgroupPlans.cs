using Humans.DemoData.People;
using Humans.Workgroups.Domain;

namespace Humans.DemoData.Workgroups;

/// <summary>
/// A working group <paramref name="Lead"/> asks for on <paramref name="Day"/>, and everything that happens to it after
/// that, in <see cref="Steps"/>. <paramref name="Due"/> is the day it hopes to be finished.
/// </summary>
internal sealed record GroupPlan(
    string Key, int Day, string Lead, string Name, string Purpose, string Deliverable, WorkgroupDeliverableKind Kind, WorkgroupAudience Audience, int? Due)
{
    public string? Second { get; init; }

    /// <summary>Only its members can see what it writes.</summary>
    public bool IsSensitive { get; init; }

    public string? Discord { get; init; }

    /// <summary>It worked for a while before the app knew about working groups, so the board only writes it down.</summary>
    public bool IsOlder { get; init; }

    public Step[] Steps { get; init; } = [];
}

/// <summary>One thing <paramref name="Who"/> does for the group on <paramref name="Day"/>.</summary>
internal abstract record Step(int Day, string Who);

internal sealed record Decide(int Day, string Who, WorkgroupStatus Status, string? Reasons = null) : Step(Day, Who);
internal sealed record GoogleGroup(int Day, string Who, string Name) : Step(Day, Who);

/// <summary>Asks to join; <paramref name="LetInBy"/> says yes the same day, or nobody has answered yet.</summary>
internal sealed record Join(int Day, string Who, string? LetInBy = null) : Step(Day, Who);
internal sealed record Leave(int Day, string Who) : Step(Day, Who);
internal sealed record TurnDown(int Day, string Who, string Person) : Step(Day, Who);
internal sealed record Lead(int Day, string Who, params string[] Coordinators) : Step(Day, Who);

/// <summary>Changes what the group makes, and when it is finished.</summary>
internal sealed record ChangeScope(int Day, string Who, string Deliverable, int Due) : Step(Day, Who);
internal sealed record Tell(int Day, string Who, WorkgroupLogKind Kind, string Text, string? Title = null, string? Meeting = null) : Step(Day, Who);
internal sealed record AskHowItGoes(int Day, string Who, string? Question) : Step(Day, Who);
internal sealed record Meet(int Day, string Who, string Title, int On, string Place, string? About = null) : Step(Day, Who)
{
    public string? Link { get; init; }
    public bool IsPublic { get; init; }
    public bool IsWeekly { get; init; }
}

internal sealed record Write(int Day, string Who, string Paper, string Text, WorkgroupDocumentKind Kind = WorkgroupDocumentKind.Deliverable) : Step(Day, Who);
internal sealed record Publish(int Day, string Who, string Paper) : Step(Day, Who);

/// <summary>Asks everybody what they think until <paramref name="Until"/>.</summary>
internal sealed record Ask(int Day, string Who, string Paper, int Until, params string[] About) : Step(Day, Who);
internal sealed record Comment(int Day, string Who, string Paper, string About, string Text) : Step(Day, Who);

/// <summary>Answers what <paramref name="To"/> said, or everything about a subject at once.</summary>
internal sealed record Answer(int Day, string Who, string Paper, string To, WorkgroupCommentDisposition Disposition, string Text) : Step(Day, Who);
internal sealed record Hide(int Day, string Who, string Paper, string From, string Reason) : Step(Day, Who);
internal sealed record Deliver(int Day, string Who, string Paper) : Step(Day, Who);

/// <summary>What the board says to a paper it was given.</summary>
internal sealed record Judge(int Day, string Who, string Paper, WorkgroupDisposition Disposition, string Text) : Step(Day, Who);
internal sealed record Finish(int Day, string Who, WorkgroupDormantReason Reason) : Step(Day, Who);

/// <summary>
/// Fifteen groups. One is in the middle of everything, one writes papers for the board, and the others are each stuck,
/// new, finished or refused in their own way.
/// </summary>
internal static class WorkgroupPlans
{
    /// <summary>The day a group is silent for exactly a month, when the app asks it for an update.</summary>
    public const int Reminded = -81;

    private const string Chapter1 = "Chapter 1: before you arrive";
    private const string Chapter2 = "Chapter 2: your first night";
    private const string Kit = "What goes in a kit";
    private const string Board = NamedPeople.Secretary;

    public static readonly IReadOnlyList<GroupPlan> All =
    [
        new("welcome-guide", -144, "ohana-lead", "Welcome guide",
            "New people ask the same twenty questions every year. We write **one short guide** that answers them, in every language we speak.",
            "a printed and online guide for first-timers", WorkgroupDeliverableKind.Report, WorkgroupAudience.Community, Due: -39)
        {
            Second = "person-115", Discord = "https://discord.example.org/welcome-guide",
            Steps =
            [
                new Decide(-138, Board, WorkgroupStatus.Active),
                new GoogleGroup(-137, Board, "welcome-guide"),
                new Join(-136, "person-123", LetInBy: "ohana-lead"),
                new Join(-136, "person-084", LetInBy: "ohana-lead"),
                new Join(-131, "person-097", LetInBy: "person-115"),
                new Meet(-134, "ohana-lead", "Kick-off", On: -133, "Community space, Valencia", "Who does what, and which questions we answer first.") { IsPublic = true },
                new Tell(-133, "person-115", WorkgroupLogKind.MeetingNotes, "Everybody picked a chapter. We keep every answer under 100 words.", "Kick-off notes", Meeting: "Kick-off"),
                new Write(-132, "ohana-lead", "How we work", "We meet every Tuesday at 19:00.\n\nSilence for a week means yes.", WorkgroupDocumentKind.Other),
                new Publish(-131, "ohana-lead", "How we work"),
                new Join(-128, NamedPeople.Keen, LetInBy: "ohana-lead"),
                new Lead(-127, "ohana-lead", "ohana-lead", "person-123"),
                new Write(-122, "person-097", Chapter2, "## Your first night\n\nThe generator stops at two. Your torch is your best friend."),
                new ChangeScope(-114, "person-123", "a printed and online guide for first-timers, also for people who come by bicycle", Due: -25),
                new Publish(-111, "person-097", Chapter2),
                new Meet(-111, "person-123", "Weekly call", On: -110, "Online", "Chapters first, then questions.")
                {
                    Link = "https://meet.example.org/welcome-guide", IsPublic = true, IsWeekly = true,
                },
                new Join(-110, "person-061", LetInBy: "person-123"),
                new Ask(-109, "person-097", Chapter2, Until: -95, "Clarity"),
                new Tell(-108, "person-097", WorkgroupLogKind.Disclosure, "My sister runs the print shop that gave us the cheapest quote. I stay out of that decision.", "Print shop"),
                new Comment(-106, "person-105", Chapter2, "Clarity", "Which generator?"),
                new Answer(-104, "person-097", Chapter2, "person-105", WorkgroupCommentDisposition.Incorporated, "The one by the kitchen. The text says so now."),
                new AskHowItGoes(-100, NamedPeople.Chair, "Will the guide be ready before tickets go on sale?"),
                new Tell(-97, "ohana-lead", WorkgroupLogKind.Update,
                    "Chapter 1 and 2 are written. Chapter 3 waits for the packing list.\n\n- Two people translate into Catalan and Dutch\n- We still need somebody for Italian",
                    "Two chapters done"),
                new Write(-95, "person-123", Chapter1, "## Before you arrive\n\nBring water, a light and something to share.\n\n1. Read the site map\n2. Tell somebody when you will arrive\n3. Come to the welcome tent first"),
                new Leave(-91, "person-084"),
                new Join(-82, "person-055", LetInBy: "person-123"),
                new Write(-80, "person-061", "Chapter 3: what to pack", "Packing list to come. *Do not publish yet.*"),
                new Tell(-79, NamedPeople.Keen, WorkgroupLogKind.Note, "The photos from last year are in the shared folder, sorted by day."),
                new Publish(-78, "person-123", Chapter1),
                new Ask(-76, "person-123", Chapter1, Until: -62, "Wording", "Missing", "Order"),
                new Comment(-75, NamedPeople.Twice, Chapter1, "Wording", "“Something to share” sounds like a gift shop. Say that it can be a song."),
                new Comment(-74, "person-047", Chapter1, "Wording", "Please say how much water."),
                new Comment(-74, "gate-second", Chapter1, "Missing", "Nada sobre llegar de noche. La mitad de la gente llega de noche."),
                new Answer(-73, "person-123", Chapter1, NamedPeople.Twice, WorkgroupCommentDisposition.Incorporated, "Changed, thank you."),
                new Comment(-73, NamedPeople.LongName, Chapter1, "Missing", "Bitte den ganzen Busfahrplan aufnehmen."),
                new Comment(-73, "person-040", Chapter1, "Order", "Put the map first."),
                new Comment(-73, "person-036", Chapter1, "Order", "The map belongs at the end, on the back cover, where you can find it in the dark."),
                new Join(-73, "person-040"),
                new Tell(-72, "person-123", WorkgroupLogKind.MeetingNotes, "Chapter 1 is open for comments until next week. Print price agreed.", "Weekly call", Meeting: "Weekly call"),
                new Answer(-72, "ohana-lead", Chapter1, "gate-second", WorkgroupCommentDisposition.Accepted, "We add a page about the night gate."),
                new Answer(-72, "ohana-lead", Chapter1, NamedPeople.LongName, WorkgroupCommentDisposition.Rejected, "It changes too often for print. We link to it."),
                new Answer(-72, "person-123", Chapter1, "Order", WorkgroupCommentDisposition.Noted, "We try both orders on five new people."),
                new Comment(-72, "person-030", Chapter1, "Missing", "Ask my neighbour, she drives a van. Her number is 600 000 000."),
                new Hide(-71, "person-123", Chapter1, "person-030", "Somebody's phone number."),
                new Meet(-71, "person-097", "Visit to the print shop", On: -59, "Calle Ejemplo 12, Zaragoza", "Paper samples. Members only, the room is small."),
                new Join(-71, NamedPeople.Volunteer),
            ],
        },

        new("statutes", -300, "person-105", "Revisión de estatutos", "Los estatutos todavía hablan del fax. Proponemos qué cambiar y por qué.",
            "una propuesta para cambiar los estatutos", WorkgroupDeliverableKind.AssemblyProposal, WorkgroupAudience.Assembly, Due: 50)
        {
            Steps =
            [
                new Decide(-292, Board, WorkgroupStatus.Active),
                new Join(-280, "consent-lead", LetInBy: "person-105"),
                new Join(-260, "production-lead", LetInBy: "person-105"),
                .. Paper(-240, "Lo que exige la ley", WorkgroupDisposition.Accepted, "Buen trabajo. La junta lo toma como punto de partida."),
                .. Paper(-210, "Mandatos más cortos para la junta", WorkgroupDisposition.Declined, "Dos años ya se quedan cortos. Traed cifras de otras asociaciones y lo volvemos a mirar."),
                .. Paper(-180, "Votar desde fuera de España", WorkgroupDisposition.Deferred, "Antes preguntamos a la abogada. Contestamos en primavera."),
                .. Paper(-165, "Informe del primer año", WorkgroupDisposition.Noted, "Gracias, queda con las actas.", WorkgroupDocumentKind.AnnualReport),
                .. Paper(-137, "Socios de honor"),
                new Tell(-76, "person-105", WorkgroupLogKind.Update, "Esperamos la respuesta de la junta sobre los socios de honor y escribimos la última parte.", "Cómo vamos"),
            ],
        },

        new("water", -200, "ice-lead", "Water on site", "Where the water comes from, who carries it and what happens when a tank is empty.",
            "a plan for water during the build", WorkgroupDeliverableKind.DecisionBrief, WorkgroupAudience.Board, Due: null)
        {
            Steps =
            [
                new Decide(-191, Board, WorkgroupStatus.Active),
                new Join(-188, "infrastructure-second", LetInBy: "ice-lead"),
                new Tell(Reminded - 30, "ice-lead", WorkgroupLogKind.Update, "We measured both wells. The second one is dry in August."),
            ],
        },

        new("conduct", -125, "consent-lead", "Conduct cases review", "We read how past complaints were handled and say what should change.",
            "a recommendation on how to handle complaints", WorkgroupDeliverableKind.Recommendation, WorkgroupAudience.Board, Due: -40)
        {
            Second = "welfare-lead", IsSensitive = true,
            Steps =
            [
                new Decide(-122, Board, WorkgroupStatus.Active),
                new Join(-120, "person-128", LetInBy: "welfare-lead"),
                new Tell(-84, "consent-lead", WorkgroupLogKind.Update, "Seven of twelve cases read. Names stay out of our notes."),
                new Write(-83, "welfare-lead", "What we found so far", "Most complaints waited too long for a first answer."),
                new Meet(-75, "consent-lead", "Case reading", On: -66, "Online") { Link = "https://meet.example.org/conduct" },
            ],
        },

        // Whoever led it asked to be forgotten, and nobody took over.
        new("winter-meetup", -215, NamedPeople.Gone, "Trobada d'hivern", "Una nit d'hivern, amb sopa i prou lloc per a tothom.", "la trobada d'hivern",
            WorkgroupDeliverableKind.Event, WorkgroupAudience.Community, Due: -45)
        {
            Steps =
            [
                new Decide(-208, Board, WorkgroupStatus.Active),
                new Join(-205, "person-130", LetInBy: NamedPeople.Gone),
                new Join(-204, "person-090", LetInBy: NamedPeople.Gone),
                new Tell(-86, "person-130", WorkgroupLogKind.Update, "La sala està reservada. Qui porta l'olla gran?"),
            ],
        },

        new("tool-library", -73, "person-132", "Shared tool library", "Forty people own the same drill. We want one shelf and a list.",
            "a tool library with rules people keep", WorkgroupDeliverableKind.DepartmentRegistration, WorkgroupAudience.Board, Due: 80),

        new("quiet-hours", -89, "person-129", "Horas de silencio, a prueba", "Probar horas de silencio en dos barrios y preguntar después a la gente.",
            "un informe sobre la prueba", WorkgroupDeliverableKind.Consultation, WorkgroupAudience.Community, Due: 20) { Second = "gate-second" },

        new("translation", -79, "production-second", "Live translation at assemblies", "So nobody votes on something they did not understand.",
            "a draft policy on languages at assemblies", WorkgroupDeliverableKind.DraftPolicy, WorkgroupAudience.Assembly, Due: 5)
        {
            Steps = [new Decide(-75, Board, WorkgroupStatus.Referred, "It overlaps with the statutes review, so the whole board should look.")],
        },

        new("fuel", -230, "person-133", "Fuel sharing pool", "Buy fuel together and split the bill.", "a shared fuel account",
            WorkgroupDeliverableKind.Other, WorkgroupAudience.Community, Due: -50)
        {
            Steps = [new Decide(-220, Board, WorkgroupStatus.Refused, "The association cannot hold money for private cars. Rideshare already does the splitting.")],
        },

        new("shop", -330, "person-134", "Fair shop", "Sell shirts and mugs to pay for art.", "a shop that pays for itself",
            WorkgroupDeliverableKind.Other, WorkgroupAudience.Board, Due: -130)
        {
            Steps =
            [
                new Decide(-320, Board, WorkgroupStatus.Active),
                new Decide(-250, Board, WorkgroupStatus.Withdrawn, "The group sold shirts under another name. Registration is withdrawn until the assembly decides about sales."),
            ],
        },

        new("first-aid", -310, "person-097", "First-aid kits", "Every barrio has a kit, and somebody who knows what is in it.", "a list of what goes in a kit",
            WorkgroupDeliverableKind.ResolutionProposal, WorkgroupAudience.Board, Due: -150)
        {
            Steps =
            [
                new Decide(-303, Board, WorkgroupStatus.Active),
                new Join(-300, "welfare-lead", LetInBy: "person-097"),
                new Write(-200, "person-097", Kit, "- Bandages\n- Saline\n- A card with the emergency numbers"),
                new Publish(-190, "person-097", Kit),
                new Deliver(-170, "person-097", Kit),
                new Judge(-162, NamedPeople.Chair, Kit, WorkgroupDisposition.Accepted, "Accepted. Production buys them."),
                new Finish(-160, "person-097", WorkgroupDormantReason.Delivered),
            ],
        },

        new("radio", -430, NamedPeople.Keen, "Late-night radio", "A small radio for the people who cannot sleep.", "a radio station for one week",
            WorkgroupDeliverableKind.Event, WorkgroupAudience.Community, Due: -365)
        {
            Steps =
            [
                new Decide(-420, Board, WorkgroupStatus.Active),
                new Tell(-395, NamedPeople.Keen, WorkgroupLogKind.Update, "The transmitter works. The licence is another story."),
                new Finish(-376, NamedPeople.Keen, WorkgroupDormantReason.Abandoned),
            ],
        },

        new("photos", -470, "person-130", "Arxiu de fotos", "Deu anys de fotos en els ordinadors de deu persones.", "un arxiu on tothom pugui buscar",
            WorkgroupDeliverableKind.Report, WorkgroupAudience.Community, Due: -330)
        {
            Steps =
            [
                new Decide(-460, Board, WorkgroupStatus.Active),
                new Meet(-450, "person-130", "Tarda de classificar", On: -440, "En línia"),
                new Decide(-310, Board, WorkgroupStatus.Dormant, "No answer since the first meeting, also not to two reminders."),
            ],
        },

        new("sewing", -400, "wellness-lead", "Sewing circle", "Costumes, repairs, and a lot of tea. Bring what is torn.", "a repair table at every event",
            WorkgroupDeliverableKind.Event, WorkgroupAudience.Community, Due: -10)
        {
            IsOlder = true,
            Steps =
            [
                new Decide(-280, Board, WorkgroupStatus.Dormant, "Nobody sews in summer. Tell us when you start again."),
                new Decide(-150, Board, WorkgroupStatus.Active),
                new Join(-149, "person-135", LetInBy: "wellness-lead"),
                new Join(-148, "person-102", LetInBy: "wellness-lead"),
                new Join(-111, NamedPeople.Suspended),
                new TurnDown(-109, "wellness-lead", NamedPeople.Suspended),
                new Tell(-77, "person-102", WorkgroupLogKind.Update, "Two machines, four chairs and forty metres of canvas. We are back."),
            ],
        },

        new("left-behind", -135, "site-lead", "What to do with everything people leave behind when they go home, from single boots to whole kitchens",
            "Last year we filled eleven bags and one trailer. We want to know who can use what, and who drives it there.",
            "a list of places that take things, with opening hours", WorkgroupDeliverableKind.Recommendation, WorkgroupAudience.Community, Due: 25)
        {
            Steps =
            [
                new Decide(-129, Board, WorkgroupStatus.Active),
                new Join(-126, "person-137", LetInBy: "site-lead"),
                new Join(-118, "person-069", LetInBy: "site-lead"),
                new Tell(-85, "person-137", WorkgroupLogKind.Update, "Tres sitios aceptan mantas y uno acepta sofás. Nadie quiere las botas sueltas."),
            ],
        },
    ];

    /// <summary>One paper of the statutes group: written, published, handed to the board and, if they had time, answered.</summary>
    private static IEnumerable<Step> Paper(int delivered, string title, WorkgroupDisposition? answer = null, string? note = null,
        WorkgroupDocumentKind kind = WorkgroupDocumentKind.Deliverable)
    {
        yield return new Write(delivered - 20, "production-lead", title, $"## {title}\n\nQué proponemos, qué cuesta y qué hemos descartado.", kind);
        yield return new Publish(delivered - 10, "production-lead", title);
        yield return new Deliver(delivered, "person-105", title);
        if (answer is { } disposition)
            yield return new Judge(delivered + 14, NamedPeople.Chair, title, disposition, note!);
    }
}
