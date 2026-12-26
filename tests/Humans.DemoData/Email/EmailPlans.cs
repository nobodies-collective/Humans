using Humans.DemoData.People;
using Humans.Email.Contracts;

namespace Humans.DemoData.Email;

/// <summary>What one person writes to another through the app, which never shows the other's address.</summary>
internal sealed record MessagePlan(int Day, string From, string To, string Text, bool SharesAddress = true);

/// <summary>Somebody who wrote their address on the list at a stand. No account until they press the button in the mail.</summary>
internal sealed record NewsletterPlan(int Day, string Name, string Mailbox, string Language, int? ConfirmedOn, bool WantsNews = true)
{
    public string Address => $"{Mailbox}@example.org";
}

/// <summary>What somebody turned on or off on their own preferences page.</summary>
internal sealed record ChoicePlan(int Day, string Person, MessageCategory Category, bool Email, bool Alert = true);

internal static class EmailPlans
{
    public const string NoSuchMailbox = "Smtp server returned: 550 5.1.1 No such user here.";
    public const string FullMailbox = "Smtp server returned: 452 4.2.2 The recipient's mailbox is over its quota.";

    /// <summary>Hasn't noticed yet.</summary>
    public const string FullsTheirMailbox = "person-046";
    public const int MailboxFullFrom = -79;

    public static readonly IReadOnlyList<MessagePlan> Messages =
    [
        new(-468, "site-lead", "infrastructure-lead", "Hi Pulley, the shade cloth from the storage is torn on one side. Do we mend it or buy new?"),
        new(-431, NamedPeople.Keen, "ice-lead", "I can bring a second freezer in my van if somebody pays the fuel. It is old but it works."),
        new(-372, "person-098", "production-lead", "Hola! Vaig deixar una capsa d'eines vermella al costat del contenidor. Si la trobes, me la guardes?"),
        new(-351, "person-088", "wellness-lead", "Thank you for sitting with my friend on Saturday night. She is fine and sends you a hug."),
        new(-344, "gate-second", "gate-lead", "Me he llevado a casa sin querer dos walkies de Gate. El lunes los mando por correo.", SharesAddress: false),
        new(-262, "person-078", "production-second", "Bonjour ! Tu cherchais quelqu'un pour conduire le camion depuis Lyon. Je suis libre toute la semaine."),
        new(-198, "power-lead", "person-061", "Ciao, ho letto nel tuo profilo che sei elettricista. Ti va di darci una mano con i quadri?"),
        new(-163, "person-048", "consent-lead", "Hi, could I join one of your training evenings without being in the team? I would like to learn first."),
        new(-141, NamedPeople.LongName, "ohana-lead", "Ich habe noch drei Kisten Lichterketten übrig. Braucht ihr welche für das Willkommenszelt?"),
        new(-127, NamedPeople.Volunteer, "infrastructure-second",
            "Hola Lumen:\n\nMe apunté a montar las estructuras, pero nunca he usado un taladro grande. ¿Me enseñas el primer día, o mejor me cambio de turno?\n\nGracias,\nElena"),
        new(-104, "person-091", "person-105", "We were on the same shift at the bar last year and you lent me a jacket. I still have it. Do you want it back at the gate?"),
        new(-90, "person-060", NamedPeople.TicketsAdmin, "Meine Schwester hat ihr Ticket mit dem alten Nachnamen gekauft. Was muss sie am Eingang zeigen?"),
        new(-83, "person-054", "ice-baby", "Salut Kasper, je peux prendre ton créneau de dimanche matin si tu prends le mien de vendredi. Ça te va ?", SharesAddress: false),
        new(-76, "person-021", "power-lead", "Il nostro barrio ha bisogno di corrente solo dalle otto a mezzanotte. Si può fare?"),
        new(-72, NamedPeople.Keen, NamedPeople.Volunteer, "Firefly! You wrote that you never used a big drill. I have three. Come and find me on the first morning."),
        new(-71, "ohana-lead", "gate-lead", "The Welcome guide says the gate opens at ten. Is that still right?"),
    ];

    public static readonly IReadOnlyList<NewsletterPlan> Newsletter =
    [
        new(-338, "Aitana Robles", "aitana.robles", "es", -337),
        new(-338, "Jürgen Falk", "j.falk", "de", -336),
        new(-338, "Mireia", "mireia.terrassa", "ca", -338),
        new(-215, "Owen Pritchard", "owen.p", "en", -213),
        new(-215, "Chiara Lombardo", "chiara.lombardo", "it", -209),
        new(-215, "Léo", "leo.pyrenees", "fr", ConfirmedOn: null),
        new(-98, "Sanne Visser", "sanne.visser", "nl", -98),
        new(-98, "Rocío del Alba Fernández-Valdemorillo", "rocio.fernandez-valdemorillo", "es", -96),
        new(-98, "Tadhg", "tadhg", "en", -94, WantsNews: false),
        new(-73, "Marina Oliver", "marina.oliver", "es", -72),
        new(-73, "Dieter", "dieter.wandert", "de", ConfirmedOn: null),
        // Nobody could read the handwriting.
        new(-73, "Núria", "nuria.vdal", "ca", ConfirmedOn: null),
    ];

    /// <summary>Has the mail with the button, and hasn't pressed it.</summary>
    public static readonly NewsletterPlan Unopened = Newsletter[^2];

    /// <summary>The one address that was copied down wrong.</summary>
    public static readonly NewsletterPlan Misspelt = Newsletter[^1];

    public static readonly IReadOnlyList<ChoicePlan> Choices =
    [
        .. "118 110 102 095 092 086 083 077 071 065 062 056 050 047 041 035 027".Split(' ')
            .Select((n, i) => new ChoicePlan(-330 + i * 15, $"person-{n}", MessageCategory.Marketing, Email: true)),
        new(-340, "person-084", MessageCategory.VolunteerUpdates, Email: false),
        new(-318, "person-093", MessageCategory.TeamUpdates, Email: false),
        new(-318, "person-093", MessageCategory.VolunteerUpdates, Email: false),
        new(-318, "person-093", MessageCategory.FacilitatedMessages, Email: false, Alert: false),
        new(-240, NamedPeople.Keen, MessageCategory.Marketing, Email: true),
        new(-199, "person-057", MessageCategory.TeamUpdates, Email: false),
        new(-152, NamedPeople.Volunteer, MessageCategory.Marketing, Email: true),
        new(-138, "person-058", MessageCategory.FacilitatedMessages, Email: false),
        new(-111, "gate-second", MessageCategory.VolunteerUpdates, Email: false),
        // Changed their mind.
        new(-101, "person-077", MessageCategory.Marketing, Email: false),
        new(-88, NamedPeople.LongName, MessageCategory.Governance, Email: true, Alert: false),
    ];
}
