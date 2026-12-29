using Humans.Base.Enums;
using Humans.Camps.Contracts;
using Humans.DemoData.People;

namespace Humans.DemoData.Barrios;

/// <summary>How this year's registration ended.</summary>
internal enum Fate
{
    Active,

    /// <summary>Has all the people it can take.</summary>
    Full,

    /// <summary>New, and nobody has looked at it yet.</summary>
    Waiting,

    Refused,

    /// <summary>Signed up and then called it off.</summary>
    Withdrawn,

    /// <summary>Was there last year and doesn't come back.</summary>
    StaysHome,
}

/// <summary>A job inside a barrio that the camps admin asks every barrio to fill, or offers it. Big barrios may have other seats.</summary>
internal sealed record BarrioJob(string Name, string Slug, string About, int Seats, int Needed, (int FromHumans, int Seats)? Big = null);

/// <summary>
/// One barrio. <paramref name="Humans"/> is how many it says will come; <paramref name="Joins"/> is the day it signs up
/// for this year's event.
/// </summary>
internal sealed record BarrioPlan(string Key, string Name, int Joins, int Humans, SpaceSize Space, SoundZone Sound)
{
    /// <summary>Who runs it. A new barrio is started by somebody newer.</summary>
    public string Lead { get; init; } = "";

    /// <summary>Took over from last year's lead, or leads beside them.</summary>
    public string? Second { get; init; }

    public bool IsHandedOver { get; init; }

    public Fate Fate { get; init; } = Fate.Active;

    /// <summary>Was at last year's event too.</summary>
    public bool WasThere { get; init; }

    /// <summary>What it was called until it changed its name this year.</summary>
    public string? FormerName { get; init; }

    public IReadOnlyList<string> OlderNames { get; init; } = [];
    public required string Short { get; init; }
    public required string Long { get; init; }
    public required string Languages { get; init; }
    public IReadOnlyList<CampVibe> Vibes { get; init; } = [];
    public YesNoMaybe Accepting { get; init; } = YesNoMaybe.Yes;
    public YesNoMaybe Kids { get; init; } = YesNoMaybe.Maybe;
    public KidsVisitingPolicy KidsVisiting { get; init; } = KidsVisitingPolicy.DaytimeOnly;
    public string? KidsArea { get; init; }
    public string? Performances { get; init; }
    public PerformanceSpaceStatus Stage { get; init; } = PerformanceSpaceStatus.No;
    public AdultPlayspacePolicy Playspace { get; init; } = AdultPlayspacePolicy.No;
    public ElectricalGrid Grid { get; init; } = ElectricalGrid.Yellow;
    public IReadOnlyList<string> Links { get; init; } = [];
    public bool IsSwiss { get; init; }
    public int Times { get; init; }
    public int Pictures { get; init; } = 1;

    /// <summary>How many may come before the gate opens, and how many of those are named already.</summary>
    public (int Slots, int Named) EarlyEntry { get; init; }

    public string Email => $"{Key["barrio:".Length..]}@example.org";
}

internal static class BarrioPlans
{
    public const string Siesta = "barrio:can-migdia";
    public const string Tea = "barrio:soggy-biscuit";
    public const string Workshop = "barrio:taller-trencat";
    public const string Cabaret = "barrio:les-moustaches";
    public const string Family = "barrio:gezellig";
    public const string Loud = "barrio:sonido-salvaje";
    public const string Stars = "barrio:observatori";
    public const string LongName = "barrio:lampshades";
    public const string Unanswered = "barrio:kombucha-klub";
    public const string Refused = "barrio:free-energy";

    /// <summary>The two leads are the app's own; the rest is what this event's barrios need.</summary>
    public static readonly IReadOnlyList<BarrioJob> Jobs =
    [
        new("Power captain", "power", "Knows what the barrio plugs in, and turns it off when Power asks.", Seats: 1, Needed: 1),
        new("Safety contact", "safety", "Reachable day and night. Knows where the extinguishers are and who is asleep where.", Seats: 1, Needed: 1, Big: (30, 2)),
        new("Leave No Trace lead", "lnt", "Makes sure the ground looks the way it did before you came.", Seats: 1, Needed: 1),
        new("Sound captain", "sound", "Holds the volume knob and answers the neighbours.", Seats: 0, Needed: 0, Big: (20, 1)),
        new("Kitchen lead", "kitchen", "Plans meals, shopping and the washing-up rota.", Seats: 2, Needed: 0),
    ];

    /// <summary>Asked for last year. Nobody needed it.</summary>
    public static readonly BarrioJob Dropped =
        new("Flag bearer", "flag", "Carries the barrio's flag in the opening parade.", Seats: 1, Needed: 0);

    private static readonly string[] Veterans = [.. Crowd.All
        .Where(p => p.Standing is Standing.Active && p.Joined < -590).OrderBy(p => p.Joined).Select(p => p.Role)];

    private static readonly string[] Newer = [.. Crowd.All
        .Where(p => p.Standing is Standing.Active && p.Joined is > -330 and < -190).OrderBy(p => p.Joined).Select(p => p.Role)];

    public static readonly IReadOnlyList<BarrioPlan> All = Led(
    [
        new(Siesta, "Can Migdia", -188, 28, SpaceSize.Sqm800, SoundZone.Green)
        {
            WasThere = true, Times = 6, Pictures = 3, EarlyEntry = (4, 4), Kids = YesNoMaybe.Yes, KidsVisiting = KidsVisitingPolicy.Yes,
            Short = "Ombra, hamaques i silenci de dues a cinc. Porta la teva tassa.",
            Long = """
                Som el barri de la migdiada. Muntem **l'ombra més gran** que podem i hi pengem totes les hamaques que caben.

                - De 14 a 17 h no es parla fort.
                - A les 17 h hi ha síndria per a tothom.
                - Si ronques, et tapem amb un barret.

                Cada persona fa dos torns de cuina i ajuda un matí a muntar o a desmuntar.
                """,
            Languages = "Català, castellano, English", Vibes = [CampVibe.ChillOut, CampVibe.Wellness],
            KidsArea = "Una catifa gran a l'ombra, contes a les 17.30 h i pintures que marxen amb aigua.",
            Links = ["https://www.instagram.com/canmigdia.example"],
        },
        new(Tea, "The Soggy Biscuit", -186, 24, SpaceSize.Sqm600, SoundZone.Blue)
        {
            WasThere = true, Times = 4, Pictures = 2, EarlyEntry = (4, 3), Kids = YesNoMaybe.Yes,
            Short = "A tea house that never closes. The kettle has been on since 2019.",
            Long = """
                Come in, sit down, have a biscuit. We pour tea **day and night** and we are quite good at listening.

                We are looking for people who like the four-in-the-morning shift. That is when the best conversations happen.

                What we ask of you: one tea shift a day, a mug, and opinions about dunking.
                """,
            Languages = "English", Vibes = [CampVibe.ChillOut, CampVibe.Sober],
            Links = ["https://soggybiscuit.example.org", "https://www.facebook.com/soggybiscuit.example"],
        },
        new(Workshop, "Taller Trencat", -185, 22, SpaceSize.Sqm1000, SoundZone.Yellow)
        {
            WasThere = true, Times = 5, Pictures = 2, EarlyEntry = (6, 6), Accepting = YesNoMaybe.Maybe, Grid = ElectricalGrid.Red,
            Short = "Trae lo que se te haya roto. Lo arreglamos juntas, o lo convertimos en otra cosa.",
            Long = """
                Un taller abierto con soldadores, máquinas de coser y demasiados tornillos.

                Cada mañana hay un banco libre para quien quiera **arreglar bicis, carpas o corazones**. Por la tarde damos talleres.

                Buscamos gente con ganas de enseñar algo, aunque sea hacer un buen nudo.
                """,
            Languages = "Castellano, English", Vibes = [CampVibe.Workshop, CampVibe.Lecture],
        },
        new("barrio:mala-idea", "Mala Idea", -183, 40, SpaceSize.Sqm1500, SoundZone.Orange)
        {
            WasThere = true, Times = 3, Fate = Fate.Full, Accepting = YesNoMaybe.No, EarlyEntry = (6, 5), Grid = ElectricalGrid.Red,
            Stage = PerformanceSpaceStatus.Yes, Performances = "DJ sets from sunset until two, karaoke one night, we never say which",
            Kids = YesNoMaybe.No, KidsVisiting = KidsVisitingPolicy.No, Playspace = AdultPlayspacePolicy.NightOnly,
            Short = "Un bar, una bola de espejos y decisiones que mañana te contaremos.",
            Long = """
                Todo empezó con «¿y si…?».

                Bailamos desde la puesta de sol. El bar es de regalo: trae algo que compartir y **pide permiso siempre**.

                Este año ya estamos al completo, pero la pista es de todo el mundo.
                """,
            Languages = "Castellano, català, English, italiano", Vibes = [CampVibe.ElectronicMusic, CampVibe.Adult],
            Links = ["https://soundcloud.com/malaidea.example"],
        },
        new("barrio:kleine-freiheit", "Kleine Freiheit", -180, 26, SpaceSize.Sqm800, SoundZone.Green)
        {
            WasThere = true, Times = 2, EarlyEntry = (3, 2), IsSwiss = true,
            Short = "Sauna, Kräutertee und kein Tropfen Alkohol. Du darfst bleiben, bis du wieder weich bist.",
            Long = """
                Unsere Sauna passt auf einen Anhänger und sechs Menschen passen in die Sauna.

                Wir sind ein **nüchternes Barrio**. Niemand erklärt sich, niemand wird gefragt, warum.

                Jeden Morgen um sieben: Sauna, kalter Eimer, Haferbrei.
                """,
            Languages = "Deutsch, English, Français", Vibes = [CampVibe.Sober, CampVibe.Wellness],
        },
        new("barrio:arcadia-pixel", "Arcadia Pixel", -176, 18, SpaceSize.Sqm450, SoundZone.Yellow)
        {
            WasThere = true, Times = 1, EarlyEntry = (2, 0), Grid = ElectricalGrid.Red, KidsVisiting = KidsVisitingPolicy.Yes, Kids = YesNoMaybe.Yes,
            Short = "Six rescued arcade machines and one very serious table-football league.",
            Long = "We carry six arcade machines into a field every year because somebody has to. Free play, always. The league final is on the last evening and there is a **cardboard crown**.",
            Languages = "English, castellano", Vibes = [CampVibe.Games],
            KidsArea = "Two machines are set low enough for small players until 20:00.",
        },
        new(Cabaret, "Les Moustaches", -174, 30, SpaceSize.Sqm1200, SoundZone.Orange)
        {
            WasThere = true, Times = 7, Pictures = 2, EarlyEntry = (5, 5), Grid = ElectricalGrid.Red,
            Stage = PerformanceSpaceStatus.Yes, Performances = "Cabaret, chanson, magie de près, scène ouverte tous les soirs à 21 h",
            OlderNames = ["Le Petit Bouc", "La Barbe !"],
            Short = "Cabaret sous toile. Fausse moustache obligatoire, talent facultatif.",
            Long = """
                Chaque soir à 21 h, la scène est à vous : **cinq minutes, un projecteur, un public gentil**.

                Le reste du temps, on répète, on coud et on boit du café.

                On cherche une personne pour les lumières et deux pour la vaisselle. On ne sait pas pourquoi personne ne veut faire la vaisselle.
                """,
            Languages = "Français, English", Vibes = [CampVibe.LiveMusic, CampVibe.Queer],
            Links = ["https://lesmoustaches.example.org"],
        },
        new("barrio:casa-queerida", "Casa Queerida", -172, 34, SpaceSize.Sqm1200, SoundZone.Yellow)
        {
            WasThere = true, Times = 3, EarlyEntry = (4, 4), Fate = Fate.Full, Accepting = YesNoMaybe.No, Playspace = AdultPlayspacePolicy.Yes,
            Kids = YesNoMaybe.No, KidsVisiting = KidsVisitingPolicy.DaytimeOnly,
            Stage = PerformanceSpaceStatus.WorkingOnIt, Performances = "Drag bingo, if the stage gets here",
            Short = "Una casa para quien no siempre tiene una. Purpurina, abrazos y una mesa muy larga.",
            Long = """
                Somos familia elegida: queer, trans, bi, dudando, y quienes nos quieren bien.

                Cenamos juntas **en una sola mesa** todas las noches. Hay un rincón tranquilo, hay un espejo grande y hay quien te hace el eyeliner.
                """,
            Languages = "Castellano, English, português", Vibes = [CampVibe.Queer, CampVibe.Adult],
        },
        new("barrio:polpo", "Polpo e Basta", -168, 20, SpaceSize.Sqm600, SoundZone.Green)
        {
            WasThere = true, Times = 2, EarlyEntry = (3, 1), Kids = YesNoMaybe.Yes, KidsVisiting = KidsVisitingPolicy.Yes,
            FormerName = "Spaghetti Occidentali",
            Short = "Pasta a mezzanotte per chi ha fame, e a mezzanotte hanno fame tutti.",
            Long = "Una cucina da campo, una pentola da cento litri e una nonna in videochiamata. Serviamo pasta **ogni notte a mezzanotte**. Portate un piatto: noi non ne abbiamo mai abbastanza.",
            Languages = "Italiano, English", Vibes = [CampVibe.ChillOut],
        },
        new(Family, "Gezellig", -165, 32, SpaceSize.Sqm1000, SoundZone.Blue)
        {
            WasThere = true, Times = 4, EarlyEntry = (4, 2), Kids = YesNoMaybe.Yes, KidsVisiting = KidsVisitingPolicy.Yes, Accepting = YesNoMaybe.Maybe,
            Short = "Het kinderdorp: vroeg op, vroeg naar bed, en daartussen heel veel water.",
            Long = """
                Wij kamperen met kinderen, en dus met schema's, pleisters en appels.

                - Ontbijt om zeven uur, voor iedereen die al wakker is
                - **Oppasrooster**, zodat alle ouders ook een avond dansen
                - Stil vanaf negen uur
                """,
            Languages = "Nederlands, English, Deutsch", Vibes = [CampVibe.Games, CampVibe.Sober],
            KidsArea = "Een omheind veldje met een zandbak, een zwembadje van 20 cm diep en altijd **twee volwassenen** erbij.",
        },
        new("barrio:quiet-carriage", "The Quiet Carriage", -160, 12, SpaceSize.Sqm300, SoundZone.Blue)
        {
            WasThere = true, Times = 1, EarlyEntry = (2, 2),
            Short = "A reading room in a tent. No phones, no small talk, very good chairs.",
            Long = "Four hundred books, twelve armchairs, one rule. Somebody reads aloud every evening at eight. **Whisper if you must.**",
            Languages = "English, français", Vibes = [CampVibe.ChillOut, CampVibe.Lecture], Pictures = 0,
        },
        new(Loud, "Sonido Salvaje", -158, 55, SpaceSize.Sqm2200, SoundZone.Red)
        {
            WasThere = true, Times = 5, Pictures = 2, EarlyEntry = (8, 8), Grid = ElectricalGrid.Norg, Kids = YesNoMaybe.No, KidsVisiting = KidsVisitingPolicy.No,
            Stage = PerformanceSpaceStatus.Yes, Performances = "Live electronics, techno, a brass band at the last sunrise",
            Short = "The big one at the end of the road. We start when the sun goes down and stop when Power says so.",
            Long = """
                Two stacks, one container full of cable and fifty people who love each other very much.

                Building starts early and it is **real work**: rigging, digging, sweeping. If you want to join, tell us what you can carry and what you can cook.

                Earplugs are at the bar. They are free. Take them.
                """,
            Languages = "English, castellano, Deutsch, italiano", Vibes = [CampVibe.ElectronicMusic, CampVibe.LiveMusic],
            Links = ["https://sonidosalvaje.example.org", "https://soundcloud.com/sonidosalvaje.example", "https://www.instagram.com/sonidosalvaje.example"],
        },
        new(Stars, "L'Observatori", -150, 16, SpaceSize.Sqm450, SoundZone.Blue)
        {
            WasThere = true, Times = 2, EarlyEntry = (2, 1), IsHandedOver = true,
            Short = "Tres telescopis i una pissarra. Cada nit sense núvols, una història del cel.",
            Long = "Apaguem els llums a les deu. Portem **tres telescopis**, mantes i una astrònoma que respon totes les preguntes, fins i tot les dolentes.\n\nDe dia fem xerrades: matemàtiques, bolets, com es fa un rellotge de sol.",
            Languages = "Català, English", Vibes = [CampVibe.Lecture, CampVibe.ChillOut],
        },
        new(LongName, "The Honourable Society for the Appreciation of Slightly Crooked Lampshades and Other Lost Causes", -118, 14, SpaceSize.Sqm300, SoundZone.Surprise)
        {
            WasThere = true, Times = 1, Grid = ElectricalGrid.Unknown,
            Short = "We collect lamps nobody wants and give them one last good summer. Members wear a tie, or a lampshade, or both, and meet every evening at dusk to switch everything on at the same moment.",
            Long = "Bring a lamp. It must be ugly and it must work. At dusk we switch them all on together and somebody makes a speech.",
            Languages = "English", Vibes = [CampVibe.Games, CampVibe.Lecture, CampVibe.Workshop], Pictures = 0,
        },
        new("barrio:etxe-txikia", "Etxe Txikia", -112, 10, SpaceSize.Sqm150, SoundZone.Green)
        {
            WasThere = true, Times = 1, Fate = Fate.Withdrawn, Accepting = YesNoMaybe.No, Grid = ElectricalGrid.OwnSupply,
            Short = "Familia txiki bat, sukalde handi bat.",
            Long = "Txikiak gara eta horrela jarraitu nahi dugu. Gosaria bederatzietan, denontzat.",
            Languages = "Euskara, castellano", Vibes = [CampVibe.ChillOut], Pictures = 0,
        },

        new("barrio:desert-otters", "Desert Otters", -148, 21, SpaceSize.Sqm600, SoundZone.Yellow)
        {
            EarlyEntry = (2, 1), Kids = YesNoMaybe.Yes, KidsVisiting = KidsVisitingPolicy.Yes, Pictures = 2,
            Short = "Mist machines, foot baths and a slide. We wash the dust off you, at least for ten minutes.",
            Long = "It is hot. We have **a foot bath for twelve**, a mist tunnel and a slide that is only a little dangerous. All water goes back into the garden.",
            Languages = "English, Nederlands", Vibes = [CampVibe.Wellness, CampVibe.Games],
            KidsArea = "The slide is for children only between 11 and 13.",
        },
        new("barrio:post", "Correos y Suspiros", -140, 9, SpaceSize.Sqm150, SoundZone.Blue)
        {
            Grid = ElectricalGrid.OwnSupply, Kids = YesNoMaybe.Yes,
            Short = "La oficina de correos. Escribe una carta y la llevamos en bici a cualquier barrio.",
            Long = "Tenemos sellos, sobres, una máquina de escribir y **cuatro bicicletas**. También guardamos cartas para el año que viene.",
            Languages = "Castellano, English, français", Vibes = [CampVibe.Workshop],
        },
        new("barrio:vuelta-al-cole", "Vuelta al Cole", -74, 15, SpaceSize.Sqm450, SoundZone.Yellow)
        {
            Fate = Fate.Waiting, Kids = YesNoMaybe.Yes, KidsVisiting = KidsVisitingPolicy.Yes, Pictures = 0,
            Short = "Un cole para mayores: recreo, plastilina y notas para tus padres.",
            Long = "Clases de media hora sobre lo que quieras aprender. Se aprueba siempre. Hay recreo.",
            Languages = "Castellano", Vibes = [CampVibe.Lecture, CampVibe.Games],
        },
        new(Unanswered, "Kombucha Klub", -72, 19, SpaceSize.Sqm600, SoundZone.Green)
        {
            Fate = Fate.Waiting, Pictures = 1,
            Short = "Forty litres of living tea, a fermentation workshop every morning and a very cold fridge that runs on the sun. We would like to be close to the kitchen, away from the dust, and next to somebody quiet, because the bubbles need rest.",
            Long = "We ferment things. Come and taste, bring a jar, take a baby home. **Yes, it is supposed to look like that.**",
            Languages = "English, Deutsch", Vibes = [CampVibe.Workshop, CampVibe.Wellness], Grid = ElectricalGrid.OwnSupply,
        },
        new(Refused, "Free Energy Lounge", -104, 30, SpaceSize.Sqm2800, SoundZone.Red)
        {
            Fate = Fate.Refused, Grid = ElectricalGrid.Norg, Pictures = 0,
            Short = "A lounge with free cans of our new energy drink, presented by the brand.",
            Long = "We bring a branded dome, hostesses, and 4,000 free cans. We need space at the main entrance.",
            Languages = "English", Vibes = [CampVibe.ElectronicMusic],
        },
        new("barrio:ultimo-baile", "El Último Baile", -900, 25, SpaceSize.Sqm800, SoundZone.Orange)
        {
            WasThere = true, Times = 8, Fate = Fate.StaysHome,
            Short = "Ocho años bailando. Este fue el último.",
            Long = "Cumbia, salsa y una despedida larga. Gracias por todo.",
            Languages = "Castellano", Vibes = [CampVibe.LiveMusic],
        },
    ]);

    public static BarrioPlan Of(string key) => All.Single(b => string.Equals(b.Key, key, StringComparison.Ordinal));

    /// <summary>
    /// Who camps where, leads left out: the bigger the barrio, the more of the crowd. Some camp on their own and are in
    /// nobody's list.
    /// </summary>
    public static IReadOnlyList<Character> Members(BarrioPlan barrio) => Homes[barrio.Key];

    private static readonly Dictionary<string, List<Character>> Homes = House();

    private static Dictionary<string, List<Character>> House()
    {
        var taken = All.SelectMany(b => new[] { b.Lead, b.Second }).ToHashSet(StringComparer.Ordinal);
        var homes = All.ToDictionary(b => b.Key, _ => new List<Character>(), StringComparer.Ordinal);
        string?[] beds = [.. All.Where(b => b.Fate is Fate.Active or Fate.Full or Fate.Withdrawn)
            .SelectMany(b => Enumerable.Repeat<string?>(b.Key, Math.Max(1, b.Humans / 6))), .. Enumerable.Repeat<string?>(null, 12)];
        foreach (var person in Crowd.All.Where(p => p.Standing is Standing.Active && !taken.Contains(p.Role)))
        {
            if (beds[person.Number * 31 % beds.Length] is { } home)
                homes[home].Add(person);
        }

        return homes;
    }

    private static BarrioPlan[] Led(BarrioPlan[] plans)
    {
        var old = new Queue<string>(Veterans);
        var fresh = new Queue<string>(Newer);
        return [.. plans.Select(plan => plan with
        {
            Lead = plan.WasThere ? old.Dequeue() : fresh.Dequeue(),
            Second = plan.IsHandedOver || plan.Humans > 25 && plan.Fate is Fate.Active or Fate.Full ? fresh.Dequeue() : null,
        })];
    }
}
