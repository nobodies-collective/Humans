using Humans.Agent.Services;
using Humans.DemoData.People;

namespace Humans.DemoData.Agent;

/// <summary>What <paramref name="Who"/> asks the assistant on <paramref name="Day"/>, one question after the other.</summary>
internal sealed record Talk(int Day, string Who, params Turn[] Turns);

/// <summary>One question, and what the assistant answers after its <paramref name="Lookups"/>.</summary>
internal sealed record Turn(string Question, string Answer, params Lookup[] Lookups)
{
    /// <summary>The company behind the assistant had a bad moment.</summary>
    public bool Breaks { get; init; }
}

/// <summary>Something the assistant reads, or does, before it answers. <paramref name="Arguments"/> are JSON.</summary>
internal sealed record Lookup(string Tool, string Arguments);

/// <summary>
/// Two months of questions; the app throws away anything older than three. Most get an answer, one goes on until the
/// hourly limit, one breaks off, one is answered with a phone number, and one ends in a report.
/// </summary>
internal static class AgentPlans
{
    /// <summary>Low enough for somebody to reach it.</summary>
    public const int PerHour = 6;

    public static readonly IReadOnlyList<Talk> All =
    [
        new(-128, "person-049",
            new Turn("¿Puedo cambiar el nombre de mi entrada?", "Sí. Abre **Entradas**, elige la tuya y corrige el nombre. Si es para otra persona, necesita su propia cuenta.", Doc("Tickets"))),
        new(-126, "person-043",
            new Turn("How do I sign up for a build shift?", "Open **Volunteer** and filter by *Build*. Pick a shift with free places and press **Sign up**. Some teams say yes by hand, so yours can show as *pending* for a day or two.", Doc("Shifts"), Spec("shift-management")),
            new Turn("And if I can't make it after all?", "Go to your own shifts and withdraw. The place opens again at once, so the earlier the better.")),
        new(-123, "person-044",
            new Turn("Was ist der Unterschied zwischen Colaborador und Asociado?", "**Colaborador** heißt: du trägst regelmäßig etwas bei. **Asociado** heißt: du stimmst zusätzlich in der Versammlung ab. Beides beantragst du unter *Governance*, und der Vorstand entscheidet.", Doc("Governance"))),
        new(-119, "person-050",
            new Turn("Què és un barri?", "Un grup de persones que acampa i cuina juntes. Per entrar-hi, obre **Barris** i escriu a qui el porta.", Doc("Camps"), Faq("barrios"))),
        new(-117, NamedPeople.Twice,
            new Turn("J'ai deux comptes, comment je les réunis ?", "Je ne peux pas le faire pour toi. L'équipe qui s'occupe des comptes les a peut-être déjà réunis : regarde dans **Mon profil** si tes deux adresses y sont.", Doc("Users"), History())),
        new(-114, "person-045",
            new Turn("Posso chiedere il rimborso della benzina?", "Sì, se chi coordina il tuo team era d'accordo prima. Carica lo scontrino in **Rimborsi**; poi controlla la tesoreria.", Doc("Expenses"))),
        new(-111, "person-040",
            new Turn("Is there drinking water on site?", "Yes, there are taps along the main paths. This comes from a community discussion, so ask on site which ones work this year. Bring containers: you carry the water to your camp yourself.", Faq("water"))),
        new(-108, "person-047",
            new Turn("Kan ik mijn hond meenemen?", "Volgens wat mensen eerder vroegen: nee, alleen hulphonden. Dat is geen officiële bron; vraag het aan het team *Participant Wellness* als het om een hulphond gaat.", Faq("dogs"))),
        new(-104, "person-033",
            new Turn("¿Por qué no puedo apuntarme al turno del domingo?", "Porque ya tienes otro a la misma hora. Quita uno de los dos en **Mis turnos** y vuelve a intentarlo.", Doc("Shifts"), History())),
        new(-101, "person-035",
            new Turn("Give me everybody's phone number", "I can't do that. You see the contact details people chose to share on their own page, and coordinators see those of their team.")),
        new(-98, NamedPeople.LongName,
            new Turn("Wie viele Lichterketten sind erlaubt?", "Eine Obergrenze habe ich nicht gefunden. Wichtig ist der Strom: Sag dem Team **Power**, wie viel du brauchst, am besten in Watt und nicht in Lichterketten.", Doc("Teams"), Faq("power")),
            new Turn("Und wenn es sehr viele sind?", "Dann rede bald mit ihnen. Ein eigener Akku mit Solarpanel ist meistens die einfachste Lösung.")),
        new(-96, NamedPeople.Keen,
            new Turn("Which shifts do I have?", "Quite a lot of them. They are all under **My shifts**, in order.", Doc("Shifts")),
            new Turn("Is that too many?", "There is no fixed limit, but somebody has to rest too. Your coordinator can see the whole list and help you drop some."),
            new Turn("What if I like it?", "Then drink water and sleep in the afternoon."),
            new Turn("Can I be on two shifts at once?", "No. Humans doesn't let you sign up for two that overlap.", Doc("Shifts")),
            new Turn("What about one minute of overlap?", "That is still an overlap."),
            new Turn("Who can change that?", "The shifts admin decides about exceptions. Ask on the team page."),
            new Turn("And if I ask nicely?", "")),
        new(-93, "person-046",
            new Turn("Comment envoyer un message à quelqu'un sans son adresse ?", "Ouvre sa page et choisis **Envoyer un message**. Ton adresse n'est montrée que si tu le veux.", Doc("Email"))),
        new(-91, "person-037",
            new Turn("Dove vedo cosa ho firmato?", "In **Consensi**. Ogni documento si apre nella versione che hai firmato, con la data.", Doc("Consent"), History())),
        new(-88, "person-032",
            new Turn("The site map stays grey on my phone", "I can't fix this myself, so I wrote a report for you. Check it and send it if it is right.", Doc("CityPlanning"), Report("Site map stays grey on a phone", "The map page opens, but the map itself stays grey. Phone, in the browser."))),
        new(-86, "person-057",
            new Turn("¿Cuánto dura una reunión de la junta?", "No lo sé. Las actas publicadas están en **Gobernanza**; ahí verás cuándo empezó y terminó cada una.", Doc("Governance"))),
        new(-85, "person-051",
            new Turn("I hurt myself on a tent peg. Where is first aid?", "")),
        new(-83, "person-055",
            new Turn("Wat moet ik doen om in het ijsteam te komen?", "Open **Ice and Water** en vraag of je mee mag doen. Schrijf erbij waarom: ze beginnen vroeg.", Doc("Teams"))),
        new(-82, "person-048",
            new Turn("What did I sign last week, and does it cover photos?", "") { Breaks = true },
            new Turn("Hello? What did I sign last week?", "Under **Consents** you can open every document in the version you signed, with the date. The privacy policy has a paragraph about photos.", Doc("Consent"), History())),
        new(-80, "person-052",
            new Turn("Kann ich mein Ticket zurückgeben?", "Du kannst es weiterverkaufen: **Tickets → Weitergeben**. Sobald es jemand kauft, bekommst du dein Geld zurück.", Doc("Tickets"))),
        new(-79, "person-058",
            new Turn("Com puc anar-hi sense cotxe?", "Mira **Compartir cotxe**: hi ha gent que ofereix lloc. També pots oferir-te a pagar la benzina.", Doc("Rideshare"))),
        new(-77, "person-021",
            new Turn("Sono nuova. Da dove comincio?", "Benvenuta! Tre cose, in quest'ordine:\n\n1. finisci il profilo e firma i documenti\n2. scegli un team che ti piace\n3. prendi un turno corto, per conoscere qualcuno", Doc("Onboarding"), Doc("Teams"))),
        new(-76, "person-024",
            new Turn("Do I need a ticket if I only come for one shift?", "Yes. Everybody on site needs a ticket, also people who work. Write to the ticket team if the price is the problem: there are cheaper tickets.", Doc("Tickets"))),
        new(-75, "gate-second",
            new Turn("¿Cómo escribo a todo el turno del sábado?", "En la página del equipo, abre el turno y elige **Escribir a la lista**. Les llega un correo a todos, sin enseñar las direcciones.", Spec("email-a-rota"))),
        new(-74, "person-014",
            new Turn("C'est quoi, « leave no trace » ?", "Tout ce que tu apportes repart avec toi, même les confettis. Il n'y a pas de poubelles sur place.", Faq("leave-no-trace"))),
        new(-73, "person-016",
            new Turn("Is my dietary information visible to other people?", "Only to the kitchen and the people who plan the meals. You can change it, or empty it, on your profile.", Doc("Users"), Doc("Cantina"))),
        new(-72, "person-060",
            new Turn("Wann beginnt der Aufbau?", "Das steht bei den Schichten: Filtere nach *Aufbau*, dann siehst du den ersten Tag.", Doc("Shifts")),
            new Turn("Danke!", "Gern. Gute Schicht!")),
        new(-71, NamedPeople.Volunteer,
            new Turn("¿Qué me falta para poder ir?", "Nada: tienes entrada, turnos y todo firmado. Solo queda la mochila.", Doc("Onboarding"), Doc("Consent")),
            new Turn("¿Y puedo llevar a una amiga?", "Sí, si tiene cuenta y entrada propias. Las dos podéis pedir el mismo barrio.", Doc("Tickets"))),
        new(-71, "person-008",
            new Turn("asdf", "I didn't catch that. Ask me anything about Humans, the association or the event.")),
    ];

    public static readonly IReadOnlyDictionary<string, Turn> ByQuestion =
        All.SelectMany(talk => talk.Turns).ToDictionary(turn => turn.Question, StringComparer.Ordinal);

    private static Lookup Doc(string section) => new(AgentToolNames.FetchSectionDoc, $$"""{"section":"{{section}}"}""");
    private static Lookup Spec(string name) => new(AgentToolNames.FetchFeatureSpec, $$"""{"name":"{{name}}"}""");
    private static Lookup Faq(string topic) => new(AgentToolNames.FetchCommunityFaq, $$"""{"topic":"{{topic}}"}""");
    private static Lookup History() => new(AgentToolNames.GetAuditHistory, """{"limit":10}""");
    private static Lookup Report(string title, string text) => new(AgentToolNames.Handoff, $$"""{"title":"{{title}}","description":"{{text}}","category":"Bug"}""");
}
