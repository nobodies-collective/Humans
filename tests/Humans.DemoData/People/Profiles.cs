using System.Globalization;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.DemoData.People;

/// <summary>What somebody writes about themselves: some fill in everything, some only what is asked.</summary>
internal static class Profiles
{
    private static readonly Dictionary<string, string[]> Bios = new(StringComparer.Ordinal)
    {
        ["es"] =
        [
            "Carpintera de día, DJ de noche. Si algo cruje, probablemente lo he construido yo.",
            "Llevo tres veranos en la cocina y sigo sin saber hacer paella para menos de cien.",
            "Me gusta el polvo, el silencio de las seis de la mañana y las listas bien hechas.",
        ],
        ["ca"] =
        [
            "Faig ombres: teles, cordes i molta paciència. Si bufa el vent, truca'm.",
            "Porto la furgoneta i quasi sempre sé on és la clau del deu.",
            "Vaig venir un cap de setmana i encara hi soc.",
        ],
        ["en"] =
        [
            "I build things that light up and then forget to bring batteries.",
            "Nurse, night owl, tea carrier. Come and sit down for a minute.",
            "First came for the art, stayed for the people who fix the water pump at 4 am.\n\nAsk me about **knots**.",
        ],
        ["de"] =
        [
            "Elektrikerin. Ja, ich habe ein Verlängerungskabel. Nein, du bekommst es nicht.",
            "Baue seit Jahren Holzkram in der Wüste und lerne jedes Mal etwas dazu.",
            "Ruhiger Mensch mit lautem Fahrrad.",
        ],
        ["it"] =
        [
            "Cucino per cinquanta come se fossimo in quattro. Portate fame.",
            "Mi occupo di suono, luci e caffè, non sempre in quest'ordine.",
            "Al primo anno ho perso una scarpa e ho trovato degli amici.",
        ],
        ["fr"] =
        [
            "Je répare des vélos et je raconte des histoires, souvent en même temps.",
            "Médiatrice dans la vraie vie, clown le reste du temps.",
            "Je viens pour le montage : c'est là que tout se passe.",
        ],
        ["nl"] =
        [
            "Ik sta graag vroeg op om de ijswagen te lossen. Echt waar.",
            "Tekent plattegronden, verdwaalt toch.",
            "Bouwt, breekt af, slaapt twee dagen.",
        ],
    };

    private static readonly string[] Interests =
    [
        "Carpentry, tents and anything with a power drill", "First aid", "Kitchen shifts", "Sound and lights",
        "Driving vans (licence C1)", "Talking to people at the gate", "Translating ES, CA and EN", "Spreadsheets, sadly",
        "Photography, only with consent", "Whatever nobody else wants to do",
    ];

    private static readonly string[] Pronouns = ["she/her", "he/him", "they/them", "ella", "él", "elle", "she/they", "sie/ihr", "iel"];
    private static readonly string[] Relationships = ["Partner", "Sister", "Brother", "Mother", "Friend"];

    /// <summary>
    /// The profile as filled in on <paramref name="today"/>: nobody was at an event later than that.
    /// <paramref name="lastEvent"/> is when the gate opened at last year's.
    /// </summary>
    public static ProfileSaveRequest Of(Character who, LocalDate today, LocalDate lastEvent)
    {
        var n = who.Number;
        var hasEmergencyContact = n % 10 < 7;
        var hasPicture = n % 9 < 4;
        var history = History(n, today, lastEvent);
        return new(
            who.Burner, who.First, who.Last,
            City: who.City, CountryCode: who.Country, Latitude: null, Longitude: null, PlaceId: null,
            Bio: n % 4 == 3 ? null : Bios[who.Language][n % 3],
            Pronouns: n % 5 == 4 ? null : Pronouns[n % Pronouns.Length],
            ContributionInterests: n % 3 == 2 ? null : Interests[n % Interests.Length],
            BoardNotes: n % 41 == 5 ? "I would rather not be in the public photos." : null,
            BirthdayMonth: n % 12 + 1, BirthdayDay: n % 28 + 1,
            EmergencyContactName: hasEmergencyContact ? $"Alex {who.Last}" : null,
            EmergencyContactPhone: hasEmergencyContact ? Phone(n + 500) : null,
            EmergencyContactRelationship: hasEmergencyContact ? Relationships[n % Relationships.Length] : null,
            NoPriorBurnExperience: history.Count == 0,
            ProfilePictureData: hasPicture ? Portrait.Draw(n) : null,
            ProfilePictureContentType: hasPicture ? "image/png" : null,
            RemoveProfilePicture: false,
            VolunteerHistory: history);
    }

    public static IReadOnlyList<ContactFieldEditDto> Contacts(Character who)
    {
        var handle = "@" + who.Role.Replace('-', '_');
        List<(ContactFieldType Type, string Value, ContactFieldVisibility Seen)> fields = (who.Number % 4) switch
        {
            0 => [(ContactFieldType.Phone, Phone(who.Number), ContactFieldVisibility.CoordinatorsAndBoard), (ContactFieldType.Telegram, handle, ContactFieldVisibility.MyTeams)],
            1 => [(ContactFieldType.Signal, Phone(who.Number), ContactFieldVisibility.AllActiveProfiles)],
            2 => [(ContactFieldType.WhatsApp, Phone(who.Number), ContactFieldVisibility.MyTeams)],
            _ => [],
        };
        return [.. fields.Select((f, i) => new ContactFieldEditDto(Id: null, f.Type, CustomLabel: null, f.Value, f.Seen, i))];
    }

    public static IReadOnlyList<ProfileLanguageInfo> Languages(Character who)
    {
        List<ProfileLanguageInfo> spoken = [new(Guid.Empty, who.Language, LanguageProficiency.Native)];
        if (!string.Equals(who.Language, "en", StringComparison.Ordinal))
            spoken.Add(new(Guid.Empty, "en", who.Number % 3 == 0 ? LanguageProficiency.Conversational : LanguageProficiency.Fluent));
        if (who.Language is not "es" && who.Number % 2 == 0)
            spoken.Add(new(Guid.Empty, "es", LanguageProficiency.Basic));
        return spoken;
    }

    private static List<CvEntry> History(int number, LocalDate today, LocalDate lastEvent)
    {
        List<CvEntry> all =
        [
            new(Guid.Empty, lastEvent, "Elsewhere", number % 2 == 0 ? "Gate and ice" : "Built the shade in the middle"),
            new(Guid.Empty, lastEvent.PlusYears(-2), "Elsewhere", "My first one"),
            new(Guid.Empty, lastEvent.PlusYears(-3).PlusMonths(2), "A small burn in the hills", null),
        ];
        return [.. all.Take(number % 4).Where(e => e.Date < today)];
    }

    /// <summary>From the range the British regulator keeps for films, so it never belongs to anybody.</summary>
    private static string Phone(int number) => string.Create(CultureInfo.InvariantCulture, $"+44 7700 900{number:D3}");
}
