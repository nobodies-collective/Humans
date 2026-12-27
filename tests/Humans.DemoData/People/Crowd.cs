using System.Globalization;

namespace Humans.DemoData.People;

/// <summary>Everybody else. Always the same people, so a page looks the same on every machine.</summary>
internal static class Crowd
{
    private const int Active = 137;
    private const int NotSigned = 13;
    private const int OldVersion = 4;
    private const int JoinedToday = 3;
    private const int Imported = 8;

    private static readonly (string Language, string Country, string[] Cities, string[] FirstNames, string[] LastNames)[] Origins =
    [
        ("es", "ES", ["Madrid", "Sevilla", "Málaga", "Valencia"],
            ["Lucía", "Javier", "Carmen", "Diego", "Elena", "Pablo", "Inés", "Álvaro", "Rocío", "Iker"],
            ["García Moreno", "Romero Díaz", "Ortega Peña", "Núñez Cano", "Delgado Ruiz", "Castro Vega", "Ibáñez Soto"]),
        ("ca", "ES", ["Barcelona", "Tarragona", "Manresa", "Palma"],
            ["Marta", "Jordi", "Núria", "Oriol", "Laia", "Biel", "Mireia", "Arnau"],
            ["Puig Serra", "Ferrer Vila", "Soler Mas", "Bosch Pla", "Camps Riera"]),
        ("en", "GB", ["London", "Leeds", "Glasgow", "Brighton"],
            ["Olivia", "Harry", "Amelia", "Jack", "Isla", "Noah", "Freya", "Callum", "Priya", "Tariq"],
            ["Smith", "Brown", "Taylor", "Okafor", "Campbell", "Patel", "Whitfield"]),
        ("de", "DE", ["Berlin", "Leipzig", "München", "Freiburg"],
            ["Lena", "Felix", "Anna", "Lukas", "Mia", "Emre", "Greta", "Ole"],
            ["Müller", "Schmidt", "Weber", "Yılmaz", "Krüger", "Baumgartner"]),
        ("it", "IT", ["Milano", "Roma", "Napoli", "Palermo"],
            ["Giulia", "Marco", "Chiara", "Luca", "Sara", "Matteo"],
            ["Rossi", "Bianchi", "Ricci", "Esposito", "Greco"]),
        ("fr", "FR", ["Lyon", "Paris", "Toulouse", "Rennes"],
            ["Camille", "Hugo", "Léa", "Louis", "Chloé", "Jules", "Aïcha", "Théo"],
            ["Martin", "Bernard", "Dubois", "Lefèvre", "N'Diaye", "Le Gall"]),
        ("nl", "NL", ["Amsterdam", "Den Haag", "Nijmegen", "Gent"],
            ["Sanne", "Daan", "Fleur", "Sem", "Noor", "Jesse"],
            ["de Vries", "Jansen", "Bakker", "Visser", "El Idrissi"]),
        ("en", "PT", ["Porto", "Lisboa", "Coimbra", "Faro"],
            ["Þórdís", "Nguyễn Ánh", "Oksana", "João", "芳", "Małgorzata"],
            ["Guðmundsdóttir", "Trần", "Kovalenko", "Conceição", "王", "Wiśniewska"]),
    ];

    private static readonly string[] SingleNames =
    [
        "Bicho", "Trasto", "Saffron", "Pixel", "Mandarina", "Zorro", "Krümel", "Tornado", "Bramble", "Luciole",
        "Moth", "Sputnik", "Pomelo", "Mistral", "Kiwi", "Cascabel", "Biscotto", "Stroopwafel", "Yeti", "Paloma",
        "Rumble", "Chispa", "Noodle", "Tramuntana", "Gecko", "Papillon", "Hoppla", "Caracol", "Juniper", "Zazou",
        "DJ Siesta", "Mama Bear", "Mr. Tent Peg", "404", "just jo",
    ];

    private static readonly string[] FirstWords =
    [
        "Glitter", "Solar", "Velvet", "Cosmic", "Neon", "Wander", "Ember", "Lunar", "Mirage", "Thunder", "Sparkle",
        "Feather", "Rusty", "Prism", "Nomad", "Desert", "Copper", "Salty", "Midnight",
    ];

    private static readonly string[] SecondWords =
    [
        "Fox", "Otter", "Comet", "Wren", "Lynx", "Heron", "Panda", "Raven", "Badger", "Whale", "Teapot", "Cactus", "Lantern",
    ];

    public static IReadOnlyList<Character> All { get; } =
    [
        .. Enumerable.Range(0, Active).Select(i => Make(i, JoinedOn(i))),
        .. Enumerable.Range(Active, NotSigned).Select(i => Make(i, -71 - (i - Active) * 11) with { Standing = Standing.NotSigned }),
        .. Enumerable.Range(Active + NotSigned, OldVersion).Select(i => Make(i, -150 - i) with { Standing = Standing.OldVersion }),
        .. Enumerable.Range(Active + NotSigned + OldVersion, JoinedToday).Select(i => Make(i, -70)),
        .. Enumerable.Range(Active + NotSigned + OldVersion + JoinedToday, Imported)
            .Select(i => Make(i, -90 - (i % Imported) * 23) with { Standing = Standing.Imported }),
    ];

    /// <summary>A few joined in the first year and more every month since; the last of them last week.</summary>
    private static int JoinedOn(int number) => -71 - (int)(660 * Math.Pow(number / (double)Active, 1.7));

    private static Character Make(int number, int joined)
    {
        var origin = Origins[number % Origins.Length];
        // How often this origin came up before, so its names are all used before one comes back.
        var turn = number / Origins.Length;
        var first = origin.FirstNames[turn % origin.FirstNames.Length];
        var last = origin.LastNames[(turn + turn / origin.FirstNames.Length) % origin.LastNames.Length];
        var words = number - SingleNames.Length;
        return new(
            string.Create(CultureInfo.InvariantCulture, $"person-{number + 1:D3}"),
            words < 0 ? SingleNames[number] : $"{FirstWords[words % FirstWords.Length]} {SecondWords[words % SecondWords.Length]}",
            first, last, origin.Language, origin.Cities[turn % origin.Cities.Length], origin.Country, joined)
        {
            Number = number + NamedPeople.All.Count,
        };
    }
}
