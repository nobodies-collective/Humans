using Humans.DemoData.People;
using Humans.Issues.Contracts;

namespace Humans.DemoData.Issues;

/// <summary>
/// Something <paramref name="Who"/> reports on <paramref name="Day"/>, from the page they were on. Without an
/// <paramref name="Area"/> nobody but an admin sees it.
/// </summary>
internal sealed record IssuePlan(int Day, string Who, IssueCategory Kind, string? Area, string Title, string Text, string Page)
{
    /// <summary>Has a picture of the phone it went wrong on.</summary>
    public bool HasPicture { get; init; }

    /// <summary>When it has to be fixed.</summary>
    public int? Due { get; init; }
    public Step[] Steps { get; init; } = [];
}

/// <summary>One thing <paramref name="Who"/> does with an issue on <paramref name="Day"/>.</summary>
internal abstract record Step(int Day, string Who);

internal sealed record Say(int Day, string Who, string Text) : Step(Day, Who)
{
    /// <summary>The answer is also the end of it.</summary>
    public bool Closes { get; init; }
}

internal sealed record Mark(int Day, string Who, IssueStatus Status) : Step(Day, Who);
internal sealed record Give(int Day, string Who, string To) : Step(Day, Who);
internal sealed record Pass(int Day, string Who, string Area) : Step(Day, Who);

/// <summary>Ties it to the ticket of whoever writes the code.</summary>
internal sealed record Tie(int Day, string Who, int Number) : Step(Day, Who);

/// <summary>
/// Half a year of reports. The app throws a closed one away after 180 days, so none of these closed long ago.
/// </summary>
internal static class IssuePlans
{
    private const IssueCategory Bug = IssueCategory.Bug;
    private const IssueCategory Wish = IssueCategory.Feature;
    private const IssueCategory Question = IssueCategory.Question;

    private const string Shifts = "Shifts";
    private const string Tickets = "Tickets";
    private const string Profiles = "Profiles";
    private const string Teams = "Teams";

    public static readonly IReadOnlyList<IssuePlan> All =
    [
        new(-176, NamedPeople.Volunteer, Bug, Shifts, "Mi turno sale dos veces en el calendario del móvil",
            "He añadido el calendario al teléfono y el turno del domingo aparece dos veces, una a las 10 y otra a las 12.\n\n¿A cuál voy?", "/Shifts/Mine")
        {
            Steps =
            [
                new Say(-175, NamedPeople.ShiftsAdmin, "A las **10**. La otra es la hora de otro país. Lo estoy mirando."),
                new Give(-175, NamedPeople.ShiftsAdmin, NamedPeople.ShiftsAdmin),
                new Mark(-174, NamedPeople.ShiftsAdmin, IssueStatus.InProgress),
                new Say(-168, NamedPeople.Volunteer, "¡Gracias! ¿Tengo que borrar el calendario y añadirlo otra vez?"),
                new Say(-161, NamedPeople.ShiftsAdmin, "Ya no hace falta: esta noche se corrige solo.") { Closes = true },
            ],
        },
        new(-152, NamedPeople.LongName, Wish, Profiles, "Mein Name passt nicht in die Liste",
            "Ich weiß, er ist lang. Aber in der Schichtliste steht nur „The One Who Always…“, und dann fragt jeder, *was* ich immer mache.", "/Shifts")
        {
            HasPicture = true,
            Steps =
            [
                new Say(-150, NamedPeople.ConsentAdmin, "On peut raccourcir le nom sur le badge, mais pas dans la liste. Désolée !"),
                new Mark(-150, NamedPeople.ConsentAdmin, IssueStatus.WontFix),
                new Say(-147, NamedPeople.LongName, "Verstehe. Könnte man wenigstens mit dem Finger drauftippen und den ganzen Namen sehen?"),
                new Mark(-146, NamedPeople.ConsentAdmin, IssueStatus.InProgress),
                new Tie(-146, NamedPeople.ConsentAdmin, 1434),
            ],
        },
        new(-130, "person-107", Bug, Tickets, "The shop says sold out, the page says 40 left",
            "Home says there are tickets. I click, and the next page says there are none. I tried on two phones.", "/Tickets/Buy")
        {
            HasPicture = true,
            Steps =
            [
                new Give(-130, NamedPeople.TicketsAdmin, NamedPeople.FormerOrganiser),
                new Say(-130, NamedPeople.FormerOrganiser, "The first wave was gone in nine minutes. The second opens tomorrow at noon."),
                new Mark(-129, NamedPeople.TicketsAdmin, IssueStatus.Resolved),
            ],
        },
        new(-130, "person-091", Bug, Tickets, "No tickets??", "It says 40 left but I can't buy any", "/Tickets/Buy")
        {
            Steps =
            [
                new Say(-129, NamedPeople.TicketsAdmin, "Somebody else saw the same thing. More tickets today at noon."),
                new Mark(-129, NamedPeople.TicketsAdmin, IssueStatus.Duplicate),
            ],
        },
        new(-116, "person-047", Question, "Governance", "Wanneer beslist het bestuur over mijn aanvraag?",
            "Ik heb me drie weken geleden aangemeld als colaborador en ik hoor niets.", "/Governance")
        {
            Steps =
            [
                new Say(-114, NamedPeople.Secretary, "Hello! The board meets every six weeks, and the next meeting is on the second Thursday. You will get a mail the same evening.") { Closes = true },
            ],
        },
        new(-104, NamedPeople.Keen, Wish, Teams, "Let me mute a team without leaving it",
            "I am in five teams. I love them all. I do not need five mails when somebody buys tape.", "/Teams/production-logistics")
        {
            Steps =
            [
                new Mark(-103, NamedPeople.TeamsAdmin, IssueStatus.Open),
                new Give(-103, NamedPeople.TeamsAdmin, NamedPeople.TeamsAdmin),
                new Say(-101, NamedPeople.TeamsAdmin, "Goed idee. Which mails would you still want: only the ones that ask you something?"),
                new Say(-100, NamedPeople.Keen, "Yes. And the ones about ice."),
            ],
        },
        new(-93, "person-035", Bug, null, "The page jumps to the top when I turn my phone",
            "I was halfway through the long form, turned the phone, and everything I typed was gone.", "/")
        {
            HasPicture = true,
        },
        new(-90, "gate-second", Bug, Shifts, "La lista de turnos no se imprime entera",
            "Imprimo la noche del sábado y la última persona se queda fuera. Es justo la que tiene la llave.", "/Shifts/Dashboard")
        {
            HasPicture = true, Due = -30,
            Steps =
            [
                new Mark(-89, NamedPeople.ShiftsAdmin, IssueStatus.InProgress),
                new Give(-89, NamedPeople.ShiftsAdmin, NamedPeople.ShiftsAdmin),
                new Say(-88, NamedPeople.ShiftsAdmin, "Lo veo aquí también. De momento, imprime en horizontal."),
                new Tie(-88, NamedPeople.ShiftsAdmin, 1434),
            ],
        },
        new(-87, "person-054", Wish, Shifts, "Afficher les pronoms à côté du nom",
            "Dans la liste d'équipe on voit le nom et la photo, mais pas les pronoms. Ils sont pourtant dans le profil.", "/Shifts")
        {
            Steps =
            [
                new Say(-86, NamedPeople.ShiftsAdmin, "This one belongs to the people who look after profiles. I'm passing it on."),
                new Pass(-86, NamedPeople.ShiftsAdmin, Profiles),
                new Mark(-85, NamedPeople.ConsentAdmin, IssueStatus.Open),
            ],
        },
        new(-84, "production-second", Question, "Budget", "Est-ce que l'essence est remboursée ?",
            "J'ai fait trois allers-retours avec ma camionnette pour chercher des tables. J'ai gardé les tickets.", "/Budget")
        {
            Steps =
            [
                new Say(-83, NamedPeople.Treasurer, "Yes, if your coordinator agreed before you drove. Did Big Truck know?"),
                new Say(-82, "production-second", "Oui, on était ensemble dans la camionnette."),
            ],
        },
        new(-80, "person-034", Bug, "Legal", "El codi de conducta en català s'acaba a mitges",
            "L'última frase del punt 4 és: «Si algú et diu que». I ja està.", "/Legal")
        {
            Steps = [new Mark(-79, NamedPeople.ConsentAdmin, IssueStatus.Open), new Give(-79, NamedPeople.ConsentAdmin, NamedPeople.ConsentAdmin)],
        },
        new(-79, NamedPeople.Volunteer, Question, Shifts, "¿Puedo hacer el turno con mi hermana?",
            "Mi hermana viene por primera vez y le da apuro ir sola. ¿Hay forma de apuntarnos juntas?", "/Shifts")
        {
            Steps =
            [
                new Say(-78, NamedPeople.ShiftsAdmin, "Sí. Busca un turno con dos huecos y apuntaos las dos el mismo día. Si solo queda uno, dímelo y os muevo yo."),
                new Mark(-72, NamedPeople.ShiftsAdmin, IssueStatus.Resolved),
            ],
        },
        new(-77, "person-021", Bug, "Onboarding", "La mail di conferma è finita nello spam",
            "L'ho trovata dopo due giorni, tra un principe e un'offerta di materassi.", "/")
        {
            Steps = [new Say(-76, NamedPeople.ConsentAdmin, "Merci ! Three people told us the same this week. We are asking the mail company.")],
        },
        new(-75, "person-063", Wish, Tickets, "Betalen in twee keer",
            "Voor wie weinig verdient zou het helpen om de helft nu te betalen en de helft een maand later.\n\nIk weet dat het werk is. Ik weet ook van vier mensen dat ze daarom niet komen.\n\n- het hoeft niet voor iedereen\n- het hoeft niet mooi te zijn\n- een lijstje op papier is ook goed", "/Tickets/Buy"),
        new(-73, "person-059", Question, Shifts, "If I signed up for the late gate shift and the early ice shift on the same night, does anybody notice before I do, or do I just have to be very brave?",
            "Asking for a friend. The friend is me.", "/Shifts/Mine"),
        new(-71, "person-006", Bug, Teams, "Impossible de quitter l'équipe",
            "Le bouton tourne, tourne, et rien.", "/Teams/gate"),
    ];
}
