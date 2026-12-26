namespace Humans.DemoData.People;

/// <summary>The people other areas ask for by role: whoever runs something, and whoever something happened to.</summary>
internal static class NamedPeople
{
    /// <summary>The account the app was installed with. Only there to make the founder an admin.</summary>
    public const string Installer = "installer";

    public const string Founder = "founder";
    public const string Chair = "chair";
    public const string Secretary = "secretary";
    public const string Treasurer = "treasurer";
    public const string TeamsAdmin = "teams-admin";
    public const string ConsentAdmin = "consent-admin";
    public const string ShiftsAdmin = "shifts-admin";
    public const string TicketsAdmin = "tickets-admin";
    public const string CampsAdmin = "camps-admin";
    public const string EventsAdmin = "events-admin";

    /// <summary>Feeds everybody, and also knows who drives where.</summary>
    public const string CantinaAdmin = "cantina-admin";

    /// <summary>Runs City Planning, so also the containers.</summary>
    public const string MapMaker = "map-maker";

    /// <summary>Ran the tickets last year, still holds that role, and never signed the new code of conduct.</summary>
    public const string FormerOrganiser = "former-organiser";

    /// <summary>Runs the store where barrios order water, power and containers.</summary>
    public const string StoreAdmin = "store-admin";

    /// <summary>An ordinary volunteer with a few shifts.</summary>
    public const string Volunteer = "volunteer";

    /// <summary>Has far more shifts than anybody else.</summary>
    public const string Keen = "keen";

    public const string LongName = "long-name";
    public const string Twice = "signed-up-twice";
    public const string SecondAccount = "second-account";
    public const string Suspended = "suspended";
    public const string Rejected = "rejected";
    public const string Flagged = "flagged";
    public const string Leaving = "leaving";
    public const string LeavingToo = "leaving-too";

    /// <summary>Asked to be forgotten half a year ago, and is.</summary>
    public const string Gone = "gone";

    public static readonly IReadOnlyList<Character> All =
    [
        new(Founder, "Marea", "Ona", "Vidal i Casals", "ca", "Barcelona", "ES", -799),
        new(Chair, "Brúixola", "Quim", "Ferrer Roca", "ca", "Girona", "ES", -797),
        new(Secretary, "Nana Lola", "Dolores", "Cifuentes Ramos", "es", "Zaragoza", "ES", -796),
        new(Treasurer, "Penny", "Siobhán", "O'Callaghan", "en", "Cork", "IE", -795),
        new(TeamsAdmin, "Patchwork", "Joris", "van der Meulen", "nl", "Utrecht", "NL", -794),
        new(ConsentAdmin, "Quiet Storm", "Amélie", "Roussel", "fr", "Nantes", "FR", -794),
        new(ShiftsAdmin, "Tetris", "Ilaria", "Monti", "it", "Bologna", "IT", -760),
        new(TicketsAdmin, "Golden Ticket", "Rubén", "Aguado Sanz", "es", "Valencia", "ES", -420),
        new(FormerOrganiser, "Old Captain", "Gerard", "Pons Mir", "ca", "Reus", "ES", -794),

        new("gate-lead", "Checkpoint", "Mateusz", "Zieliński", "en", "Wrocław", "PL", -751),
        new("gate-second", "Dusty Fox", "Carla", "Benítez Luna", "es", "Sevilla", "ES", -508),
        new("infrastructure-lead", "Pulley", "Tomás", "Arribas Gil", "es", "Madrid", "ES", -748),
        new("infrastructure-second", "Lumen", "Freja", "Østergaard", "en", "Aarhus", "DK", -466),
        new("power-lead", "Amp", "Lorenzo", "De Santis", "it", "Torino", "IT", -640),
        new("wellness-lead", "Harbour", "Imogen", "Ashworth", "en", "Bristol", "GB", -733),
        new("consent-lead", "Ask First", "Nadia", "Benali", "fr", "Marseille", "FR", -590),
        new("welfare-lead", "Soft Landing", "Jonas", "Reinhardt", "de", "Hamburg", "DE", -431),
        new("ice-lead", "Below Zero", "Noor", "de Wit", "nl", "Rotterdam", "NL", -702),
        new("site-lead", "Spreadsheet Sue", "Susana", "Iglesias Prieto", "es", "A Coruña", "ES", -745),
        new("production-lead", "Big Truck", "Pau", "Soler Grau", "ca", "Lleida", "ES", -744),
        new("production-second", "Van Tetris", "Céline", "Marchetti", "fr", "Lyon", "FR", -389),
        new("ohana-lead", "Nest", "Beatriz", "Lobo Antunes", "en", "Lisboa", "PT", -520),
        new("ice-baby", "Ice Ice Maybe", "Kasper", "Lindholm", "en", "Göteborg", "SE", -205),

        new(Volunteer, "Firefly", "Elena", "Márquez Ríos", "es", "Granada", "ES", -297),
        new(Keen, "Never Sleeps", "Bram", "Hoekstra", "nl", "Groningen", "NL", -455),
        new(LongName, "The One Who Always Brings Too Many Fairy Lights", "Maximiliana-Konstanze",
            "von Hohenberg-Schwarzenfels", "de", "Klagenfurt am Wörthersee", "AT", -330),
        new(Twice, "Echo", "Malik", "Haddad", "fr", "Bruxelles", "BE", -480),
        new(SecondAccount, "Echo Again", "Malik", "Haddad", "fr", "Bruxelles", "BE", -141),
        new(Suspended, "Loud Neighbour", "Víctor", "Sanchís Bou", "es", "Alicante", "ES", -412),
        new(Rejected, "Testy", "Testy", "McTestface", "en", "London", "GB", -167),
        new(Flagged, "Gandalf", "Gandalf", "Grey", "en", "Oxford", "GB", -118),
        new(Leaving, "Tumbleweed", "Annika", "Brandt", "de", "Köln", "DE", -565),
        new(CampsAdmin, "Compass Rose", "Marlies", "Brouwer", "nl", "Haarlem", "NL", -742),
        new(EventsAdmin, "Second Encore", "Baptiste", "Lemaire", "fr", "Lille", "FR", -470),
        new(CantinaAdmin, "Two Ladles", "Assumpta", "Riera Bonet", "ca", "Vic", "ES", -610),
        new(MapMaker, "Contour Line", "Hannes", "Eggers", "de", "Bremen", "DE", -605),
        new(StoreAdmin, "Loose Change", "Aoife", "Brannigan", "en", "Galway", "IE", -650),
        new(LeavingToo, "Adiós", "Íñigo", "Etxeberria", "es", "Bilbao", "ES", -233),
        new(Gone, "Papallona", "Berta", "Camprubí Oller", "ca", "Vic", "ES", -610),
    ];
}
