using Humans.DemoData.Barrios;
using Humans.DemoData.People;
using Humans.Events.Services.Dtos;
using NodaTime;

namespace Humans.DemoData.Programme;

/// <summary>What the moderator says about an entry, or what its host does with it later.</summary>
internal enum Verdict
{
    Approved,

    /// <summary>Nobody has looked at it yet.</summary>
    Waiting,
    Rejected,

    /// <summary>Has to change something, and hasn't.</summary>
    SentBack,

    /// <summary>Had to change something, did, and waits again.</summary>
    Improved,

    /// <summary>Was approved, and the host calls it off.</summary>
    Withdrawn,

    /// <summary>Was approved, and the moderator corrected it afterwards.</summary>
    Corrected,
}

/// <summary>
/// One entry in the programme. <paramref name="By"/> is a barrio or a person; <paramref name="Day"/> is a day of the
/// event, 0 the first. <paramref name="Starts"/> null means all day.
/// </summary>
internal sealed record Act(string By, string Title, string Kind, int Day, LocalTime? Starts, int Minutes, string About)
{
    /// <summary>For a person: where. A barrio's entries happen at the barrio.</summary>
    public string Venue { get; init; } = ProgrammePlans.Plaza;
    public string? Where { get; init; }
    public string? Host { get; init; }

    /// <summary>Every day it happens. Empty for once.</summary>
    public int[] Repeats { get; init; } = [];

    /// <summary>The barrio's own order of what matters most.</summary>
    public int Priority { get; init; } = 3;
    public Verdict Verdict { get; init; } = Verdict.Approved;
    public string? Reason { get; init; }

    public bool IsBarrio => By.StartsWith("barrio:", StringComparison.Ordinal);
}

internal static class ProgrammePlans
{
    public const string Plaza = "The Plaza";
    public const string Dome = "The Big Dome";
    public const string Fire = "The Fire";
    public const string Tree = "Under the Old Olive";
    public const string Pond = "The Pond That Isn't";
    public const string Barn = "The Barn";

    public static readonly IReadOnlyList<(string Name, string About, string Where, bool IsUsed)> Venues =
    [
        (Plaza, "The middle of everything. No roof, lots of dust, everybody walks past.", "Middle of the site", true),
        (Dome, "Shade by day, stage by night. Holds two hundred sitting, more if they like each other.", "North side of the plaza", true),
        (Fire, "From sunset. Bring a log or a story.", "South field, 200 m from the plaza", true),
        (Tree, "Quiet, cool, carpets. Shoes off.", "East, on the way to free camping", true),
        (Pond, "There was water here once. Good acoustics now.", "West, behind the art field", true),
        (Barn, "Closed: the roof has opinions.", "Outside the fence", false),
    ];

    private static readonly int[] EveryDay = [0, 1, 2, 3, 4, 5, 6];
    private static readonly int[] MostDays = [1, 2, 3, 4, 5];

    public static readonly IReadOnlyList<Act> All =
    [
        new(BarrioPlans.Siesta, "Síndria a les cinc", "Food and drink", 1, new(17, 0), 45, "Síndria freda per a tothom. **Porta un ganivet** si en tens, i ganes de tacar-te.") { Repeats = MostDays, Priority = 1 },
        new(BarrioPlans.Siesta, "Migdiada col·lectiva", "Chillout", 0, new(14, 0), 180, "Hamaques, ombra i silenci. Si no saps dormir de dia, t'ensenyem.") { Repeats = EveryDay, Priority = 2 },
        new(BarrioPlans.Siesta, "Contes a l'ombra", "Kids", 2, new(17, 30), 45, "Tres contes, dos ninots i una catifa. En català, i amb gestos en tots els altres idiomes.") { Repeats = [2, 4], Priority = 3 },

        new(BarrioPlans.Tea, "The four-in-the-morning cup", "Chillout", 1, new(4, 0), 120, "For everyone still awake and everyone already awake. **You don't have to talk.** You may.") { Repeats = EveryDay[1..], Priority = 1 },
        new(BarrioPlans.Tea, "Dunking: a practical introduction", "Workshop", 1, new(16, 0), 60, "How long is too long? We have eleven kinds of biscuit, a stopwatch and no shame.") { Priority = 2 },
        new(BarrioPlans.Tea, "Grand final of the dunking league", "Other", 5, new(16, 0), 60, "The last biscuit standing wins. Bring your own mug and a towel.") { Priority = 3 },
        new(BarrioPlans.Tea, "Slow letter reading", "Chillout", 3, new(16, 30), 60, "Bring a letter you never sent. Read it, or ask us to.") { Priority = 4, Verdict = Verdict.Waiting },

        new(BarrioPlans.Workshop, "Arregla tu bici (o la mía)", "Workshop", 0, new(10, 0), 120, "Herramientas, parches y paciencia. Aprendes a arreglarla tú: así solo vienes una vez.") { Repeats = [0, 2, 4], Priority = 1 },
        new(BarrioPlans.Workshop, "Soldar sin miedo", "Workshop", 1, new(18, 0), 90, "Tu primer circuito, tu primera quemadura pequeña y una **luz que parpadea** para llevarte. Máximo 12 personas.") { Priority = 2 },
        new(BarrioPlans.Workshop, "Cose un bolsillo donde haga falta", "Workshop", 3, new(18, 0), 90, "Tres máquinas de coser y mucha tela. Los pantalones de Elsewhere siempre necesitan más bolsillos.") { Priority = 3 },
        new(BarrioPlans.Workshop, "Taller de fuego", "Workshop", 2, new(22, 0), 120, "Hacemos antorchas y las probamos.")
        {
            Priority = 4, Verdict = Verdict.Improved, Reason = "Fire needs a safety person and a place that isn't full of wood. Who keeps the bucket, and can this move to the Fire?",
        },

        new("barrio:mala-idea", "Karaoke de malas decisiones", "Party", 3, new(21, 0), 180, "Tú eliges la canción, nosotras elegimos cuándo se acaba.") { Priority = 1 },
        new("barrio:mala-idea", "La pista abre", "Party", 0, new(21, 30), 270, "Desde la puesta de sol hasta las dos. Bola de espejos de tamaño **ridículo**.") { Repeats = EveryDay, Priority = 2 },
        new("barrio:mala-idea", "Consentimiento para principiantes y para listos", "Adults", 1, new(19, 0), 60, "Una hora de juegos para aprender a decir sí, no y todavía no lo sé. Vestidos, sentados y con risa.") { Priority = 3 },

        new("barrio:kleine-freiheit", "Sauna um sieben", "Spiritual / Healing", 0, new(7, 0), 90, "Heiß, kalt, Haferbrei. Handtuch mitbringen, Gespräche vergessen.") { Repeats = EveryDay, Priority = 1 },
        new("barrio:kleine-freiheit", "Nüchtern tanzen", "Party", 4, new(20, 0), 120, "Zwei Stunden, laute Musik, kein Alkohol. Danach kannst du dich noch an alles erinnern.") { Priority = 2 },
        new("barrio:kleine-freiheit", "Meeting: One day at a time", "Spiritual / Healing", 1, new(12, 0), 60, "An open meeting for anybody who doesn't drink or use today. What is said here stays here.") { Repeats = MostDays, Priority = 3 },

        new(BarrioPlans.Cabaret, "Scène ouverte", "Other", 1, new(21, 0), 120, "Cinq minutes, un projecteur, un public gentil. **Inscription au bar** avant 20 h, moustache fournie.") { Repeats = MostDays, Priority = 1 },
        new(BarrioPlans.Cabaret, "Le Grand Cabaret de la fin", "Other", 5, new(22, 0), 150, "Tout ce qui a marché pendant la semaine, et deux ou trois choses qui n'ont pas marché du tout.") { Priority = 2 },
        new(BarrioPlans.Cabaret, "Magie de près, de très près", "Kids", 2, new(18, 0), 45, "Des cartes, des pièces et une colombe en papier. Asseyez-vous devant, regardez les mains.") { Priority = 4 },
        new(BarrioPlans.Cabaret, "Répétition générale", "Other", 5, new(21, 30), 60, "Vous pouvez regarder. Nous préférerions que non.") { Priority = 9, Verdict = Verdict.Waiting },

        new("barrio:casa-queerida", "La mesa larga", "Food and drink", 0, new(20, 30), 90, "Una mesa, todas las sillas que encontremos y lo que haya. Trae un plato y a alguien que esté solo.") { Repeats = EveryDay, Priority = 1 },
        new("barrio:casa-queerida", "Eyeliner para cualquiera", "Workshop", 3, new(19, 0), 60, "Pulso firme no incluido. Todos los ojos son bienvenidos.") { Priority = 2 },
        new("barrio:casa-queerida", "Drag bingo", "Party", 4, new(22, 0), 120, "Si llega el escenario, hay bingo. Si no llega, también.") { Priority = 3, Verdict = Verdict.Corrected, Reason = "Moved the end to midnight: sound hours." },

        new("barrio:polpo", "Pasta a mezzanotte", "Food and drink", 1, new(0, 0), 90, "Cento litri d'acqua, dieci chili di spaghetti. **Porta un piatto**: noi non ne abbiamo mai abbastanza.") { Repeats = EveryDay[1..], Priority = 1 },
        new("barrio:polpo", "Gnocchi con la nonna (in videochiamata)", "Workshop", 2, new(11, 0), 120, "La nonna guarda, la nonna giudica, la nonna ha sempre ragione.") { Priority = 2 },

        new(BarrioPlans.Family, "Modderkeuken", "Kids", 0, new(9, 30), 90, "Zand, water, pannen. Trek iets aan wat vies mag worden. Ouders ook.") { Repeats = EveryDay, Priority = 1 },
        new(BarrioPlans.Family, "Lampionnenoptocht", "Kids", 4, new(20, 30), 60, "We make lanterns at five and walk at half past eight, once around the plaza and home to bed.") { Priority = 2 },
        new(BarrioPlans.Family, "Lampionnen knutselen", "Kids", 4, new(17, 0), 90, "Papier, wilgentakken en lijm op plekken waar geen lijm hoort.") { Priority = 3 },

        new("barrio:quiet-carriage", "Read aloud at eight", "Chillout", 0, new(20, 0), 45, "One chapter a night. If you miss one, somebody will whisper you what happened.") { Repeats = EveryDay, Priority = 1 },
        new("barrio:quiet-carriage", "Silent book club", "Chillout", 2, new(11, 0), 90, "Everybody reads their own book. At the end nobody discusses it.") { Repeats = [2, 5], Priority = 2 },

        new(BarrioPlans.Loud, "Opening night", "Party", 0, new(22, 0), 240, "Two stacks, one sunset. **Earplugs at the bar**, take them.") { Priority = 1 },
        new(BarrioPlans.Loud, "Brass at sunrise", "Party", 6, new(6, 30), 90, "Eleven people with trumpets who haven't slept. Bring coffee for them.") { Priority = 2 },
        new(BarrioPlans.Loud, "How a sound system works", "Workshop", 2, new(17, 0), 60, "We take one apart. Then we find out if we can put it back together before dark.") { Priority = 3 },
        new(BarrioPlans.Loud, "All-night machine music", "Party", 3, new(22, 0), 480, "It starts simple and it doesn't stay that way.") { Priority = 4 },
        new(BarrioPlans.Loud, "Afterparty behind the container", "Party", 4, new(6, 0), 240, "You know where.") { Priority = 8, Verdict = Verdict.Rejected, Reason = "Sound hours end at 06:00 and the neighbours' cows start at 06:05. Not this one, sorry." },

        new(BarrioPlans.Stars, "El cel d'aquesta nit", "Other", 0, new(22, 30), 90, "Tres telescopis, una pissarra i una astrònoma. Si hi ha núvols, expliquem què hi ha **darrere** dels núvols.") { Repeats = EveryDay, Priority = 1 },
        new(BarrioPlans.Stars, "Fem un rellotge de sol", "Workshop", 1, new(12, 0), 60, "Un pal, unes pedres i molta seguretat en el sol.") { Priority = 2, Verdict = Verdict.SentBack, Reason = "Lovely. Can you say how many people fit, and whether children can come?" },

        new(BarrioPlans.LongName, "The Switching On of the Lamps", "Other", 0, new(21, 45), 30, "At dusk, all at once. A speech is made. It is short, or it is not.") { Repeats = EveryDay, Priority = 1 },
        new(BarrioPlans.LongName, "Annual General Meeting of the Society, With Minutes of the Last One", "Other", 4, new(19, 0), 45, "Apologies for absence, matters arising, any other lampshades.") { Priority = 2, Verdict = Verdict.Waiting },

        new("barrio:desert-otters", "Foot baths and a slide", "Chillout", 0, new(12, 0), 300, "Twelve pairs of feet at a time. The slide is only a little dangerous, and between 11 and 13 it belongs to the children.") { Repeats = EveryDay, Priority = 1 },
        new("barrio:desert-otters", "Synchronised swimming without water", "Workshop", 3, new(12, 30), 60, "Noses pegged, toes pointed. We perform at the pond that isn't, at five.") { Priority = 2 },
        new("barrio:post", "Escribe una carta, la llevamos en bici", "Workshop", 1, new(11, 0), 180, "Sellos, sobres, máquina de escribir. Repartimos a cualquier barrio **antes de la cena**.") { Repeats = MostDays, Priority = 1 },

        new(NamedPeople.Founder, "Welcome home: opening circle", "Other", 0, new(19, 0), 60, "New here? Start here. Forty minutes of what to do, where to go and whom to hug. **Ask first.**") { Venue = Plaza, Host = "Marea and friends" },
        new(NamedPeople.Founder, "The burn", "Other", 5, new(22, 30), 90, "Stand behind the rope, listen to the people in red, and be quiet for the first minute.") { Venue = Fire, Where = "Inside the big circle, on the ground" },
        new(NamedPeople.Volunteer, "Guitarra mala, canciones buenas", "Chillout", 2, new(23, 0), 90, "Sé cuatro acordes. Con cuatro acordes se puede tocar casi todo.") { Venue = Fire, Host = "Firefly" },
        new(NamedPeople.Volunteer, "Croquetas de mi abuela", "Food and drink", 4, new(13, 0), 90, "Hacemos doscientas y las regalamos. Vienes a liar o vienes a comer, pero vienes.") { Venue = Plaza, Host = "Firefly", Verdict = Verdict.Waiting },
        new(NamedPeople.Keen, "Morning stretch for people who overdid it", "Spiritual / Healing", 1, new(9, 0), 45, "Slow, kind, and mostly lying down.") { Venue = Tree, Repeats = MostDays, Where = "Bring something to lie on" },
        new("person-044", "Yoga ohne Sprüche", "Spiritual / Healing", 2, new(8, 0), 60, "Eine Stunde Bewegung. Niemand sagt dir, was dein Herz fühlt.") { Venue = Dome, Repeats = [2, 3, 4] },
        new("person-051", "Lost and found sculpture", "Workshop", 0, null, 1440, "We build one thing all week out of what people lose. If you find your sock, you may keep it.") { Venue = Plaza, Repeats = EveryDay },
        new("person-059", "Choir for people who can't sing", "Workshop", 3, new(19, 0), 90, "Four voices, no notes on paper, and one concert half an hour later.") { Venue = Dome },
        new("person-070", "Acroyoga : tomber ensemble", "Workshop", 3, new(10, 30), 90, "On apprend d'abord à tomber. Le reste vient tout seul.") { Venue = Tree },
        new("person-085", "Una storia al giorno", "Chillout", 1, new(23, 30), 30, "Mezz'ora, un fuoco, una storia vera. Se non è vera, è ben raccontata.") { Venue = Fire, Repeats = MostDays },
        new("person-099", "Swap shop", "Other", 1, new(15, 0), 120, "Bring a thing, take a thing. Nothing here has a price.") { Venue = Plaza, Repeats = [1, 3, 5] },
        new("person-107", "Talk: how the desert got its water back", "Other", 4, new(18, 0), 60, "Pictures from fifteen years of planting trees two valleys from here, by somebody with dirt under their nails.") { Venue = Dome, Host = "Dr. Pala" },
        new("person-115", "Sunset saxophone", "Chillout", 2, new(20, 45), 45, "Just me, the pond that isn't, and whoever stops walking.") { Venue = Pond, Repeats = [2, 5] },
        new("person-123", "Cold brew cupping", "Food and drink", 2, new(10, 0), 60, "Six beans, one ice block, strong opinions.") { Venue = Tree, Verdict = Verdict.Withdrawn },
        new("person-122", "Crypto and you", "Workshop", 2, new(16, 0), 60, "How to get in early. Bring your phone and your wallet.") { Venue = Dome, Verdict = Verdict.Rejected, Reason = "We don't buy or sell here, and this sells something. You are welcome with something else." },
        new("person-127", "Naked life drawing", "Adults", 3, new(16, 0), 90, "Paper and charcoal are there. Drawing or being drawn, both are fine. No photos, ever.") { Venue = Tree, Verdict = Verdict.Waiting },
        new("person-131", "Zine in an hour", "Workshop", 5, new(12, 0), 75, "Eight pages, one sheet, scissors. We print twenty and leave them on the toilets.") { Venue = Dome, Verdict = Verdict.Waiting },
    ];

    /// <summary>Arcadia Pixel keeps its programme in a spreadsheet and uploads it.</summary>
    public const string Uploader = "barrio:arcadia-pixel";

    /// <summary>What was in the spreadsheet. The league and the lesson are at the same time, which the moderator will see.</summary>
    public static IReadOnlyList<BulkCsvRow> Uploaded(Func<int, string> dateOf) =>
    [
        new(2, null, "Table-football league, first round", "Teams of two. No spinning. The rules are on the wall and they are **final**.", "Other", dateOf(1), "18:00", 120, "At the table with the flag", "The referee", true, "1,2,3,4", 1),
        new(3, null, "Table-football final", "The one with the cardboard crown.", "Other", dateOf(5), "18:00", 90, null, "The referee", false, null, 2),
        new(4, null, "High score hour", "Whoever tops the board at seven chooses the music until eight.", "Party", dateOf(2), "18:30", 60, null, null, true, "2,3,4", 3),
        new(5, null, "Repairing an arcade machine with a hairdryer", "It works more often than it should.", "Workshop", dateOf(3), "12:00", 60, null, null, false, null, 4),
    ];
}
