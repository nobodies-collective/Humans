using Humans.DemoData.People;

namespace Humans.DemoData.Preapprovals;

/// <summary>What becomes of a promise. When it is claimed, and when it is used up, is the story of the claim.</summary>
internal enum Outcome
{
    /// <summary>Asked for, and nobody has answered yet.</summary>
    Asked,

    Promised,
    Declined,
    Revoked,
}

/// <summary>
/// Money the association promises <paramref name="Who"/>, a role, on <paramref name="Day"/>. <paramref name="For"/> is
/// what it says next to their name, and what the story calls it.
/// </summary>
internal sealed record PromisePlan(string Who, int Day, string For, Outcome Outcome = Outcome.Promised)
{
    /// <summary>They asked for it themselves, in these words. Null: a manager gave it.</summary>
    public string? Asking { get; init; }

    /// <summary>What they add a day later.</summary>
    public string? OnSecondThought { get; init; }

    /// <summary>What they ask for, where everybody gets something else.</summary>
    public decimal? Asked { get; init; }

    /// <summary>What they get, if that isn't what they asked for.</summary>
    public decimal? Granted { get; init; }

    /// <summary>Changed later, on <see cref="ChangedOn"/>.</summary>
    public decimal? ChangedTo { get; init; }

    /// <summary>The day the amount is changed or the promise is taken back.</summary>
    public int ChangedOn { get; init; }

    /// <summary>Why it was declined or taken back.</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// A pot of money for promises, opened on <paramref name="Day"/> and to be claimed by the day <paramref name="ClaimBy"/>.
/// <paramref name="Account"/> is one of Finance's own.
/// </summary>
internal sealed record PotPlan(string Name, int Day, int ClaimBy, string Account, string Description, params PromisePlan[] Promises)
{
    /// <summary>Everybody gets this much. Null: it differs.</summary>
    public decimal? PerPerson { get; init; }

    public decimal? Ceiling { get; init; }
    public string[] Managers { get; init; } = [];
    public bool TakesApplications { get; init; } = true;
    public int? ClosedOn { get; init; }
}

internal static class PreapprovalPlans
{
    private const string Travel = "Low income travel support";
    private const string Volunteer = NamedPeople.Volunteer;
    private const string Keen = NamedPeople.Keen;

    public static readonly IReadOnlyList<PotPlan> All =
    [
        new("Travel support, last year", -446, -330, Travel, "Help with the journey for people who otherwise couldn't come. One amount for everybody, paid back after the event against your tickets.",
            new("consent-lead", -440, "Marseille") { Asking = "Bus from Marseille, and the train from Barcelona." },
            new("gate-second", -438, "Sevilla") { Asking = "Night bus from Sevilla. I'm on the gate crew the whole week." },
            new(NamedPeople.Twice, -430, "Bruxelles") { Asking = "J'ai trouvé un covoiturage depuis Bruxelles, il me manque l'essence." },
            new(Keen, -428, "Groningen", Outcome.Declined) { Asking = "It is a long way by bicycle.", Reason = "There is a van from Groningen with a free seat. We put you two in touch." },
            new(NamedPeople.Leaving, -436, "Köln", Outcome.Revoked) { ChangedOn = -389, Reason = "Not coming this year after all." },
            new(NamedPeople.FormerOrganiser, -334, "Reus", Outcome.Asked) { Asking = "Is it too late to ask?" })
            { PerPerson = 180m, Ceiling = 1500m, Managers = ["wellness-lead"] },

        new("Workshop materials", -242, -112, "Workshop materials", "For whoever teaches something between two events: the material, not your time.",
            new("power-lead", -230, "Welding course") { Granted = 160m },
            new(Volunteer, -214, "Bike repair evening") { Granted = 75m },
            new("ice-lead", -205, "Screen printing") { Granted = 120m },
            new("site-lead", -198, "Clay and kiln", Outcome.Revoked) { Granted = 90m, ChangedOn = -160, Reason = "The kiln broke." })
            { Ceiling = 600m, Managers = [NamedPeople.ShiftsAdmin], TakesApplications = false, ClosedOn = -120 },

        new("Creativity grants", -186, -64, "Art grants", "For whatever makes people stop and look. Tell us what it is, what it costs and how it goes home again.",
            new("infrastructure-lead", -170, "Wind organ") { Asked = 1400m, Granted = 1200m, Asking = "A wind organ of old drainpipes, five metres high. It hums from about force three. It comes apart and goes home in one van." },
            new("infrastructure-second", -166, "Lantern parade") { Granted = 650m },
            new("power-lead", -158, "Mirror maze", Outcome.Revoked)
            {
                Asked = 900m,
                Asking = "Twelve old wardrobe doors with mirrors, and a way through. I have the doors, I need the frame.",
                ChangedOn = -74,
                Reason = "The insurance won't cover mirrors this year. Keep the doors, and ask again.",
            },
            new("site-lead", -150, "Sound garden") { Granted = 500m, ChangedTo = 620m, ChangedOn = -108 },
            new("production-lead", -141, "Story tent") { Asked = 480m, Asking = "Una carpa petita, catifes i algú que explica. Tinc les catifes." },
            new(Keen, -133, "Fire-breathing bicycle", Outcome.Declined) { Asked = 2400m, Asking = "A bicycle that breathes fire.", Reason = "We would love to see it, but not next to the straw." },
            new(Volunteer, -84, "Letterbox", Outcome.Asked)
            {
                Asked = 140m,
                Asking = "Un buzón para cartas que nunca se enviaron. Se pueden leer, o contestar.",
                OnSecondThought = "Un buzón para cartas que nunca se enviaron. Se pueden leer, o contestar. Con techo, por si llueve.",
            },
            new(NamedPeople.LongName, -76, "Fairy light forest", Outcome.Asked)
            {
                Asked = 1100m,
                Asking = "Ein Wald aus Lichterketten: vierzig Stangen, achthundert Meter Kabel und eine Batterie, die ich schon habe. Man geht hinein, und je weiter man geht, desto langsamer blinkt es. Am letzten Abend darf sich jede und jeder eine Lampe mitnehmen.",
            })
            { Ceiling = 4500m, Managers = [NamedPeople.Founder, "ohana-lead"] },

        new("Travel support", -128, 45, Travel, "Help with the journey for people who otherwise couldn't come. One amount for everybody, paid back against your tickets.",
            new(Volunteer, -122, "Granada") { Asking = "Autobús nocturno desde Granada, y luego el tren." },
            new("consent-lead", -118, "Marseille") { Asking = "Train de Marseille, pour la première réunion et pour l'événement." },
            new("gate-second", -110, "Sevilla") { Asking = "Tren desde Sevilla para la visita, y vuelta." },
            new("production-second", -104, "Lyon", Outcome.Revoked) { ChangedOn = -81, Reason = "Céline drives the van down, and that is paid for." },
            new("ohana-lead", -100, "Lisboa"),
            new("ice-baby", -100, "Göteborg"),
            new("infrastructure-second", -100, "Aarhus"),
            new(NamedPeople.LeavingToo, -98, "Bilbao", Outcome.Declined) { Asking = "Vengo en coche con cuatro amigos.", Reason = "The four of them have already asked, for the same car." },
            new(NamedPeople.Twice, -79, "Bruxelles", Outcome.Asked) { Asking = "Le bus de nuit de Bruxelles, comme l'année dernière. Cette fois je garde les billets." },
            new("welfare-lead", -73, "Hamburg", Outcome.Asked) { Asking = "Nachtzug bis Paris, dann weiter." })
            { PerPerson = 250m, Ceiling = 5000m, Managers = ["wellness-lead", NamedPeople.ShiftsAdmin] },

        new("Site visit costs", -85, -20, Travel, "For whoever comes along to look at the site before the build.") { PerPerson = 60m, TakesApplications = false },
    ];

    /// <summary>What the story calls a promise.</summary>
    public static string KeyOf(PotPlan pot, PromisePlan promise) => $"promise:{pot.Name}/{promise.For}";
}
