using Humans.DemoData.People;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;

namespace Humans.DemoData.Governance;

/// <summary>
/// Somebody asks the board to become a Colaborador or an Asociado on <paramref name="Day"/>, and says
/// <paramref name="Why"/>. The board accepts at its next meeting, unless the plan says something else.
/// </summary>
internal sealed record ApplicationPlan(string Who, MembershipTier Tier, int Day, string Why)
{
    /// <summary>What they did for the association. Only an Asociado says so.</summary>
    public string? Did { get; init; }

    public AsociadoCriteria Because { get; init; } = AsociadoCriteria.VolunteerAndBurnContributor;

    public string? More { get; init; }

    /// <summary>What the board answers when it says no.</summary>
    public string? Refusal { get; init; }

    public int? WithdrawnOn { get; init; }

    /// <summary>Stays a volunteer when the term ends, instead of asking for another one.</summary>
    public bool Lapses { get; init; }

    /// <summary>What board members say while it waits, in the order of <see cref="ApplicationPlans.Board"/>. Null hasn't voted.</summary>
    public (VoteChoice Vote, string? Note)?[] Votes { get; init; } = [];
}

/// <summary>
/// The first Asociados are the people who started the association. Everybody else asks the board, which meets every six
/// weeks or so. What came in after its last meeting still waits.
/// </summary>
internal static class ApplicationPlans
{
    public const int LastMeeting = -83;

    public static readonly IReadOnlyList<int> Meetings =
        [-780, -729, -690, -640, -590, -540, -500, -440, -390, -330, -285, -240, -195, -150, -118, LastMeeting];

    /// <summary>Everybody with a seat today, in the order they were seated.</summary>
    public static readonly IReadOnlyList<string> Board =
        [NamedPeople.Chair, NamedPeople.Secretary, NamedPeople.Treasurer, NamedPeople.Founder, "wellness-lead", "power-lead"];

    public static readonly IReadOnlyList<ApplicationPlan> All =
    [
        // The people who started it.
        Asociado(NamedPeople.Founder, -791,
            "Fa anys que muntem festes entre amics. Vull que tinguem una associació de debò, amb comptes clars i on tothom pugui decidir.",
            "He trobat el terreny, he parlat amb l'ajuntament i he convençut la resta.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.Chair, -791,
            "Vull ajudar que l'associació duri més que les persones que la vam començar, i que les decisions es prenguin entre tots.",
            "He escrit els primers estatuts i he portat les reunions.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.Secretary, -790,
            "Llevo toda la vida en asociaciones de barrio. Sé llevar un libro de actas y me gusta que las cosas queden escritas.",
            "Registré la asociación y guardo todos los papeles.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.Treasurer, -790,
            "I am good with numbers and bad at dancing. Let me look after the money so that everybody else can dance.",
            "Opened the bank account and set up the books.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.TeamsAdmin, -789,
            "Ik wil dat iedereen die wil helpen ook een plek vindt. Dat lukt alleen als iemand het overzicht houdt.",
            "Alle teams opgezet en hun coördinatoren gezocht.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.ConsentAdmin, -788,
            "Je veux que chaque personne qui vient chez nous soit accueillie, écoutée et protégée. C'est aussi une question de règles.",
            "J'ai écrit le code de conduite et j'accueille les nouvelles personnes.", AsociadoCriteria.OriginalElector),
        Asociado(NamedPeople.FormerOrganiser, -788,
            "Vaig vendre les primeres entrades amb una llibreta. M'agradaria continuar ajudant i votar què en fem, d'aquesta festa.",
            "He portat la venda d'entrades des del primer dia.", AsociadoCriteria.OriginalElector) with
        {
            Lapses = true,
        },

        // The first coordinators.
        Asociado("gate-lead", -737,
            "I run the gate, so I am the first person everybody meets. I would like a say in who we are, not only in who gets in.",
            "Built the gate crew from three friends to twenty people.", AsociadoCriteria.EventLead),
        Asociado("infrastructure-lead", -737,
            "Monto y desmonto todo esto cada año. Quiero poder votar antes de que alguien decida hacerlo el doble de grande.",
            "Coordiné el primer montaje: vallas, sombras y agua.", AsociadoCriteria.EventLead),
        Asociado("site-lead", -735,
            "Me importa cómo dejamos el sitio. Quiero que eso esté en las decisiones y no solo en la lista de tareas del último día.",
            "Llevo la limpieza final y el trato con los vecinos.", AsociadoCriteria.EventLead),
        Asociado("production-lead", -735,
            "Porto els camions i sé què costa cada quilòmetre. A l'assemblea fa falta algú que ho digui abans de votar.",
            "He organitzat tot el transport del primer any.", AsociadoCriteria.EventLead),
        Asociado("wellness-lead", -731,
            "People look after each other here, and I want to keep it that way as we grow. That needs somebody in the room when we vote.",
            "Started the wellness tent and trained everybody in it.", AsociadoCriteria.EventLead),
        Asociado(NamedPeople.ShiftsAdmin, -731,
            "Mi piacciono i turni che tornano e le persone che dormono abbastanza. Vorrei decidere insieme quanto lavoro chiediamo.",
            "Ho messo insieme il piano dei turni e trovato chi mancava.", AsociadoCriteria.SustainedRole),

        Asociado("ice-lead", -698,
            "Ik sta om vijf uur op om ijs rond te brengen. Wie zo vroeg opstaat, wil daarna ook graag meepraten over de plannen.",
            "Twee ton ijs per dag, twee zomers lang.", AsociadoCriteria.EventLead),
        Colaborador("person-137", -712, "Ayudo en la barra y en la limpieza desde el primer año, y me gustaría comprometerme un poco más con el grupo."),
        Colaborador("person-135", -700, "Ik help graag bij de opbouw en wil ook buiten het evenement om iets voor de vereniging betekenen."),
        Colaborador("person-134", -696, "J'aimerais donner un coup de main toute l'année, surtout pour les traductions et l'accueil des nouveaux.") with { Lapses = true },
        Colaborador("person-133", -652, "Faccio il cuoco e ho tempo in inverno. Vorrei aiutare con la cucina della squadra e con gli acquisti."),
        Colaborador("person-132", -648, "Ich habe eine Werkstatt und viel Werkzeug. Ich möchte das ganze Jahr über mitbauen und nicht nur im Sommer.") with { Lapses = true },
        Colaborador("person-130", -644, "Fa dos anys que vinc als dissabtes de taller. M'agradaria formar part de l'equip que ho manté tot en marxa."),
        Asociado("power-lead", -603,
            "Porto la corrente a tutti e so quanto gasolio beviamo. Vorrei votare anche su come consumarne meno.",
            "Ho progettato l'impianto e non è mai saltato niente. Quasi.", AsociadoCriteria.EventLead),
        Colaborador("person-128", -598, "I moved here two years ago and this is where I made my friends. I would like to give something back in the quiet months."),
        Asociado("consent-lead", -552,
            "Le consentement ne se décrète pas, il s'organise. Je veux que l'association lui donne du temps, un budget et une voix.",
            "J'ai formé l'équipe consentement et répondu au téléphone la nuit.", AsociadoCriteria.EventLead),
        Colaborador("person-123", -550, "I design posters for a living and I am happy to do ours, on time, for as long as nobody asks for Comic Sans."),
        Asociado("ohana-lead", -512,
            "Some of our volunteers need a room more than they need a wristband. I want to help decide how we make space for them.",
            "Found rooms for eleven people last summer.", AsociadoCriteria.SustainedRole),

        // This year.
        Asociado("gate-second", -455,
            "Hago las noches en la puerta y me sé el nombre de medio festival. Quiero que las noches también se escuchen en la asamblea.",
            "Cuatro noches de puerta y una formación para gente nueva.", AsociadoCriteria.RepeatAttendeeAndBurnLead),
        Colaborador("person-115", -452, "I look after the radio batteries, the lost property and anybody who looks lost. I would like to do it with a badge."),
        Colaborador("person-105", -402, "Trabajo en una gestoría y puedo echar una mano con el papeleo que nadie quiere hacer. Me divierte, de verdad."),
        Colaborador(NamedPeople.TicketsAdmin, -400, "Vengo del mundo de los conciertos y sé vender entradas sin que se caiga la web. Me encantaría ayudar todo el año."),
        Asociado("welfare-lead", -345,
            "Nachts um vier sitze ich im ruhigen Zelt und höre zu. Ich möchte, dass wir in der Versammlung genauso gut zuhören.",
            "Das Welfare-Zelt aufgebaut und achtzehn Leute dafür ausgebildet.", AsociadoCriteria.EventLead),
        Asociado("person-137", -342,
            "Hace un año que soy colaboradora. Ya conozco a todo el mundo y quiero asumir también la parte aburrida: leer cuentas y votar.",
            "Llevo la barra del equipo y organicé la cena de invierno.", AsociadoCriteria.SustainedRole),
        Colaborador("person-097", -340, "Soy enfermera y me gustaría preparar bien el botiquín y los cursos de primeros auxilios, con tiempo y sin prisas."),
        Colaborador("person-090", -297, "Faig fotos i sé guardar-les. Vull ordenar l'arxiu de l'associació i demanar permís a qui hi surt."),
        Asociado(NamedPeople.Keen, -295,
            "Ik doe al meer diensten dan goed voor me is. Laat me dan ook meebeslissen over hoe we het volgend jaar slimmer doen.",
            "Eenenveertig diensten. Ik heb het nageteld.", AsociadoCriteria.VolunteerAndBurnContributor),
        Asociado("person-084", -250,
            "Ich finde euch toll und möchte so schnell wie möglich mitbestimmen. Ich war im Sommer zum ersten Mal dabei.",
            "Zwei Schichten am Tor.", AsociadoCriteria.VolunteerAndBurnContributor) with
        {
            Refusal = "Schön, dass du dabei bist! Asociados haben mindestens ein Jahr lang mitgearbeitet. Werde zuerst Colaborador und frag uns nächstes Jahr noch einmal.",
        },
        Colaborador("person-084", -205, "Danke für die ehrliche Antwort. Dann fange ich so an: Ich übernehme das Lager und zähle im Winter die Zeltstangen."),
        Colaborador("person-078", -201, "J'aimerais aider à préparer le programme et à répondre aux artistes. J'ai du temps le week-end.") with { WithdrawnOn = -198 },
        Colaborador("person-069", -160, "Vorrei diventare colaborador perché mi serve un certificato di volontariato per l'università entro il mese prossimo.") with
        {
            Refusal = "Il certificato lo può avere ogni volontario: scrivi a Nana Lola e te lo prepara. Per diventare colaborador ti chiediamo prima qualche mese con una squadra.",
        },
        Colaborador("person-055", -112, "Ik wil graag helpen met de website en de vertalingen, het hele jaar door en niet alleen in de zomer.") with { WithdrawnOn = -106 },
        Colaborador("person-040", -128, "I speak four languages and I hate silence in a queue. Use me for welcome calls and for anybody who writes in Portuguese."),

        // Still waiting for the next meeting.
        Asociado("infrastructure-second", -80,
            "I have built with this crew for two seasons and I now plan half of the build. I would like to vote on the budget I am asked to stay inside.",
            "Planned the shade over the kitchen, and it is still standing.", AsociadoCriteria.EventLead | AsociadoCriteria.SustainedRole) with
        {
            Votes =
            [
                (VoteChoice.Yay, "Two solid years. Easy yes."), (VoteChoice.Yay, null), (VoteChoice.Yay, "The only budget that came back under."),
                (VoteChoice.Yay, null), (VoteChoice.Yay, "Kind to tired people, too."), (VoteChoice.Abstain, "We share a flat, so I sit this one out."),
            ],
        },
        Asociado("production-second", -78,
            "Je conduis les camionnettes depuis un an et je voudrais comprendre comment on décide de ce qu'on met dedans.",
            "Tous les trajets Lyon–Lleida de l'année dernière.", AsociadoCriteria.VolunteerAndBurnContributor) with
        {
            Votes =
            [
                (VoteChoice.Maybe, "Good work, but it is only one year. Shall we ask Big Truck?"), null, (VoteChoice.Yay, "Every receipt, on time."),
                (VoteChoice.No, "Not yet. I would rather say yes next year than explain an exception now."),
            ],
        },
        Colaborador("person-061", -77, "Sono elettricista e abito a due ore dal sito. Posso venire nei fine settimana, anche in inverno, per la manutenzione.") with
        {
            Votes = [null, null, null, null, null, (VoteChoice.Yay, "Finalmente un altro elettricista.")],
        },
        Asociado(NamedPeople.LongName, -75,
            """
            Ich bringe seit Jahren zu viele Lichterketten mit und noch nie hat sich jemand beschwert. Inzwischen plane ich das Licht für den ganzen Platz, rede mit den Nachbarn über dunkle Stunden und achte darauf, dass wir weniger Strom brauchen als im Jahr davor.

            Ich möchte Asociada werden, weil solche Dinge in der Versammlung entschieden werden: wie hell wir sind, wie laut wir sind und wie wir den Ort verlassen. Ich lese lange Dokumente gern und stimme nicht nach Gefühl ab.
            """,
            """
            - Lichtplan für den ganzen Platz, zwei Jahre hintereinander
            - Zwölf Leute angelernt, die jetzt ohne mich zurechtkommen
            - Alle Lichterketten auf 12 Volt umgebaut
            """,
            AsociadoCriteria.VolunteerAndBurnContributor | AsociadoCriteria.RepeatAttendeeAndBurnLead | AsociadoCriteria.SustainedRole) with
        {
            More = "Im Januar bin ich drei Wochen nicht erreichbar. Fragen bitte vorher, oder an Patchwork.",
            Votes = [(VoteChoice.Yay, null), (VoteChoice.Maybe, "¿Alguien le ha preguntado por las facturas de la luz?")],
        },
        Colaborador("person-047", -73, "Ik ben net verhuisd en zoek een club mensen die dingen maakt. Bouwen, schilderen of koken: zeg maar waar jullie me nodig hebben."),
        Asociado(NamedPeople.TicketsAdmin, -72,
            "Llevo un año con las entradas y ya he aprendido por qué cuestan lo que cuestan. Ahora quiero poder votarlo.",
            "Toda la venta de este año, sin colas y sin sustos.", AsociadoCriteria.SustainedRole),
    ];

    /// <summary>What an Asociado understands their job to be, in their own language.</summary>
    public static string Understanding(string language) => language switch
    {
        "es" => "Leer las cuentas, venir a las asambleas y votar pensando en todos, no solo en mi equipo.",
        "ca" => "Venir a les assemblees, llegir els comptes i votar pensant en tothom, no només en el meu equip.",
        "de" => "Zu den Versammlungen kommen, die Abrechnung lesen und für alle abstimmen, nicht nur für mein Team.",
        "it" => "Venire alle assemblee, leggere i conti e votare pensando a tutti, non solo alla mia squadra.",
        "fr" => "Venir aux assemblées, lire les comptes et voter en pensant à tout le monde, pas seulement à mon équipe.",
        "nl" => "Naar de vergaderingen komen, de cijfers lezen en stemmen voor iedereen, niet alleen voor mijn team.",
        _ => "Come to the assemblies, read the accounts, and vote for everybody and not just for my own team.",
    };

    /// <summary>What people write when their term ends and they want another one.</summary>
    public static string Again(string language) => language switch
    {
        "es" => "Mi periodo termina y quiero seguir dos años más. Sigo en el mismo equipo y con las mismas ganas.",
        "ca" => "S'acaba el meu període i vull continuar dos anys més, amb el mateix equip i les mateixes ganes.",
        "de" => "Meine Amtszeit endet und ich möchte zwei weitere Jahre dabei sein, im selben Team und genauso gern.",
        "it" => "Il mio periodo finisce e vorrei continuare per altri due anni, con la stessa squadra e la stessa voglia.",
        "fr" => "Mon mandat se termine et je voudrais continuer deux ans de plus, avec la même équipe et la même envie.",
        "nl" => "Mijn termijn loopt af en ik ga graag nog twee jaar door, met hetzelfde team en evenveel zin.",
        _ => "My term is ending and I would like to stay for two more years, with the same team and just as gladly.",
    };

    private static ApplicationPlan Colaborador(string who, int day, string why) => new(who, MembershipTier.Colaborador, day, why);

    private static ApplicationPlan Asociado(string who, int day, string why, string did, AsociadoCriteria because) =>
        new(who, MembershipTier.Asociado, day, why) { Did = did, Because = because };
}
