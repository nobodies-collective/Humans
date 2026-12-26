using System.Globalization;
using System.Resources;
using Humans.Base.Extensions;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Governance;
using Humans.Governance.Domain;
using NodaTime;

namespace Humans.DemoData.Governance;

/// <summary>
/// One general assembly, held on <paramref name="Day"/>. It is announced and its voting opens some days before, and
/// closes at the end of the assembly.
/// </summary>
internal sealed record AssemblyPlan(string Key, int Day, string Place, Texts Intro, ItemPlan[] Items)
{
    public int Drafted { get; init; }
    public int? Announced { get; init; }
    public int? Opened { get; init; }
    public LocalTime Time { get; init; } = new(17, 30);

    /// <summary>The day the ballots are destroyed, which the app allows six weeks after the vote.</summary>
    public int? Shredded { get; init; }
}

/// <summary>
/// Something the assembly votes on. An election has a <see cref="Role"/> and <see cref="Candidates"/>; everything else
/// has a title and a text. <paramref name="Ballots"/> is what the voters choose, one word each and starting over when
/// there are more voters than words: <c>yes</c>, <c>no</c>, <c>blank</c>, or the candidates in order as letters, like
/// <c>ba</c>. A <c>-</c> doesn't vote.
/// </summary>
internal sealed record ItemPlan(string Ballots, Texts? Title = null, Texts? Text = null)
{
    private static readonly ResourceManager Words = new(typeof(GovernanceResource));

    public string? Role { get; init; }
    public string[] Candidates { get; init; } = [];

    /// <summary>The candidate with a page of their own.</summary>
    public string? WithPage { get; init; }

    public int Seats { get; init; } = 1;
    public RequiredMajority Majority { get; init; } = RequiredMajority.Simple;

    /// <summary>Who else is asked, for advice: their votes are counted apart.</summary>
    public IndicativeAudience AlsoAsks { get; init; } = IndicativeAudience.None;

    public string? Link { get; init; }

    /// <summary>Why it is taken off the agenda after voting opened.</summary>
    public string? Cancelled { get; init; }

    /// <summary>The founder looks at the count before the vote is over, which the app writes down for everybody to see.</summary>
    public bool IsPeekedAt { get; init; }

    /// <summary>An election is called after the seat, as the app's own form does.</summary>
    public IReadOnlyDictionary<string, string> Name => Role is null
        ? Title!
        : CultureCatalog.SupportedCultureCodes.ToDictionary(c => c,
            c => Words.GetString($"Governance_Position_{Role}", CultureInfo.GetCultureInfo(c))!, StringComparer.Ordinal);
}

/// <summary>
/// The first assembly was in a room, the second on a call, then one in a hurry about the budget. The next one is in two
/// weeks and people are voting; the one after that is a date and an idea.
/// </summary>
internal static class AssemblyPlans
{
    public const string Official = "es";

    public static readonly AssemblyPlan First = new("assembly:first", -700, "Centro cívico, sala grande, Barcelona", new()
    {
        ["es"] = "Primera convocatoria a las 17:30, segunda a las 18:00. Después cenamos juntos: trae algo para compartir.",
        ["en"] = "First call at 17:30, second call at 18:00. We eat together afterwards: bring something to share.",
        ["ca"] = "Primera convocatòria a les 17:30, segona a les 18:00. Després sopem junts: porta alguna cosa per compartir.",
    },
    [
        new("yes yes yes yes yes -", new() { ["es"] = "Acta fundacional", ["en"] = "Minutes of the founding meeting" }, new()
        {
            ["es"] = "Se aprueba el acta de la reunión en la que se fundó la asociación.",
            ["en"] = "To approve the minutes of the meeting that founded the association.",
        }),
        new("ab a ab a ba -") { Role = "VicePresident", Candidates = [NamedPeople.FormerOrganiser, "site-lead"] },
        new("abc ab a cab ba - ac blank") { Role = "Vocal", Candidates = ["wellness-lead", "gate-lead", "infrastructure-lead"] },
        new("no no yes no blank -", new() { ["es"] = "Cuota de socio de 20 euros al año", ["en"] = "A membership fee of 20 euros a year" }, new()
        {
            ["es"] = "Cada Asociado pagaría 20 euros al año, para cubrir el seguro y el alquiler del almacén.",
            ["en"] = "Every Asociado would pay 20 euros a year, to cover the insurance and the rent of the storage room.",
        }),
    ])
    { Drafted = -732, Announced = -718, Opened = -705, Shredded = -655 };

    public static readonly AssemblyPlan Second = new("assembly:second", -290, "https://meet.example.org/asamblea-general", new()
    {
        ["es"] = "La sala se abre a las 17:15. Primera convocatoria a las 17:30, segunda a las 18:00. Las cuentas están en la carpeta de Asociados.",
        ["en"] = "The room opens at 17:15. First call at 17:30, second call at 18:00. The accounts are in the Asociados folder.",
    },
    [
        new("yes yes yes blank - yes", new() { ["es"] = "Acta de la asamblea anterior", ["en"] = "Minutes of the previous assembly" }, new()
        {
            ["es"] = "Se aprueba el acta de la primera asamblea general.",
            ["en"] = "To approve the minutes of the first general assembly.",
        }),
        new("yes yes yes no yes blank yes -", new() { ["es"] = "Cuentas del último evento", ["en"] = "Accounts of the last event" }, new()
        {
            ["es"] = "Ingresos de 49.300 €, gastos de 47.120 €. El sobrante pasa a la reserva.",
            ["en"] = "Income of €49,300, costs of €47,120. What is left goes into the reserve.",
        }) { Link = "https://example.org/cuentas/ultimo-evento" },
        new("ab abd ba bac dab adb - blank ab") { Role = "Vocal", Seats = 2, Candidates = ["wellness-lead", "power-lead", "consent-lead", "ohana-lead"], IsPeekedAt = true },
        new("yes no yes yes no", new() { ["es"] = "Asambleas siempre en línea", ["en"] = "Assemblies always online" }, new()
        {
            ["es"] = "Modificar el artículo 12 de los estatutos: todas las asambleas se celebran en línea. Hace falta una mayoría de dos tercios.",
            ["en"] = "Amend article 12 of the statutes: every assembly is held online. This needs a majority of two thirds.",
        }) { Majority = RequiredMajority.TwoThirds },
        new("yes no", new() { ["es"] = "Mover el evento a junio", ["en"] = "Move the event to June" }, new()
        {
            ["es"] = "El evento pasaría a la primera semana de junio: menos viento, más calor.",
            ["en"] = "The event would move to the first week of June: less wind, more heat.",
        }) { AlsoAsks = IndicativeAudience.Colaboradores },
        new("yes no yes", new() { ["es"] = "Uso del nombre de la asociación", ["en"] = "Using the association's name" }, new()
        {
            ["es"] = "Quién puede usar el nombre y el logotipo en eventos propios, y con qué condiciones.",
            ["en"] = "Who may use the name and the logo for their own events, and on which terms.",
        }) { Cancelled = "El texto enviado no era el definitivo. Vuelve a la próxima asamblea. / The text sent out was not the final one. It comes back at the next assembly." },
    ])
    { Drafted = -325, Announced = -312, Opened = -297 };

    public static readonly AssemblyPlan Extraordinary = new("assembly:extraordinary", -82, "https://meet.example.org/asamblea-extraordinaria", new()
    {
        ["es"] = "Asamblea extraordinaria: dos puntos, media hora. Hay que firmar el alquiler de los contenedores esta semana.",
        ["en"] = "An extraordinary assembly: two items, half an hour. The container rental has to be signed this week.",
    },
    [
        new("yes yes yes - yes blank yes no", new() { ["es"] = "Ampliar el presupuesto de infraestructura", ["en"] = "More budget for infrastructure" }, new()
        {
            ["es"] = "Sumar 1.950 € a la partida de infraestructura para los aseos y la grúa. Sale de la reserva.",
            ["en"] = "Add €1,950 to the infrastructure budget for the toilets and the crane. It comes out of the reserve.",
        }) { Link = "https://example.org/presupuesto/infraestructura" },
        new("a b c - blank") { Role = "VicePresident", Candidates = ["gate-lead", "ice-lead", "gate-second"] },
    ])
    { Drafted = -96, Announced = -94, Opened = -85, Time = new(19, 0) };

    public static readonly AssemblyPlan Next = new("assembly:next", -57, "Casa de asociaciones, sala 2, Zaragoza · https://meet.example.org/asamblea-anual", new()
    {
        ["es"] = "Primera convocatoria a las 17:30, segunda a las 18:00, en Zaragoza o por videollamada. Puedes votar aquí desde hoy y cambiar tu voto hasta que cierre la asamblea.",
        ["en"] = "First call at 17:30, second call at 18:00, in Zaragoza or on the call. You can vote here from today, and change your vote until the assembly ends.",
        ["ca"] = "Primera convocatòria a les 17:30, segona a les 18:00, a Saragossa o per videotrucada. Pots votar aquí des d'avui i canviar el vot fins que s'acabi l'assemblea.",
        ["de"] = "Erste Einberufung um 17:30, zweite um 18:00, in Zaragoza oder per Video. Du kannst ab heute hier abstimmen und deine Stimme bis zum Ende der Versammlung ändern.",
        ["fr"] = "Première convocation à 17 h 30, deuxième à 18 h, à Saragosse ou en visio. Tu peux voter ici dès aujourd'hui et changer ton vote jusqu'à la fin de l'assemblée.",
        ["it"] = "Prima convocazione alle 17:30, seconda alle 18:00, a Saragozza o in videochiamata. Puoi votare qui da oggi e cambiare il voto fino alla fine dell'assemblea.",
        ["nl"] = "Eerste oproep om 17:30, tweede om 18:00, in Zaragoza of via video. Je kunt hier vanaf vandaag stemmen en je stem wijzigen tot de vergadering is afgelopen.",
    },
    [
        new("ab - a ba - blank") { Role = "Secretary", Candidates = [NamedPeople.Secretary, "consent-lead"] },
        new("ab - cab - - d") { Role = "Vocal", Seats = 2, Candidates = ["consent-lead", NamedPeople.Keen, "ohana-lead", "person-137"], WithPage = "consent-lead" },
        new("yes - yes yes - no", new()
        {
            ["es"] = "Presupuesto de este año", ["en"] = "This year's budget", ["ca"] = "Pressupost d'enguany", ["de"] = "Haushalt für dieses Jahr",
            ["fr"] = "Budget de cette année", ["it"] = "Bilancio di quest'anno", ["nl"] = "Begroting voor dit jaar",
        }, new()
        {
            ["es"] = "La junta propone un presupuesto de 77.000 €. El detalle por equipos está en la página de presupuesto.",
            ["en"] = "The board proposes a budget of €77,000. The budget page has the detail for every team.",
            ["ca"] = "La junta proposa un pressupost de 77.000 €. El detall per equips és a la pàgina de pressupost.",
            ["de"] = "Der Vorstand schlägt einen Haushalt von 77.000 € vor. Die Einzelheiten je Team stehen auf der Budget-Seite.",
            ["fr"] = "Le bureau propose un budget de 77 000 €. Le détail par équipe est sur la page du budget.",
            ["it"] = "Il direttivo propone un bilancio di 77.000 €. Il dettaglio per squadra è nella pagina del bilancio.",
            ["nl"] = "Het bestuur stelt een begroting van € 77.000 voor. De details per team staan op de begrotingspagina.",
        }) { Link = "https://example.org/presupuesto/este-ano" },
        new("yes - blank no - yes", new()
        {
            ["es"] = "Votar en línea antes de la asamblea", ["en"] = "Voting online before the assembly", ["ca"] = "Votar en línia abans de l'assemblea",
            ["de"] = "Online abstimmen vor der Versammlung", ["fr"] = "Voter en ligne avant l'assemblée", ["it"] = "Votare online prima dell'assemblea",
            ["nl"] = "Online stemmen vóór de vergadering",
        }, new()
        {
            ["es"] = "Modificar el artículo 12 de los estatutos: se puede votar en línea desde el día en que se abre la votación. Hace falta una mayoría de dos tercios.",
            ["en"] = "Amend article 12 of the statutes: votes may be cast online from the day voting opens. This needs a majority of two thirds.",
        }) { Majority = RequiredMajority.TwoThirds },
        new("no - yes yes - blank", new()
        {
            ["es"] = "Una noche sin música", ["en"] = "One night without music", ["ca"] = "Una nit sense música", ["de"] = "Eine Nacht ohne Musik",
            ["fr"] = "Une nuit sans musique", ["it"] = "Una notte senza musica", ["nl"] = "Eén nacht zonder muziek",
        }, new()
        {
            ["es"] = "La noche del jueves, sin sonido amplificado en ningún sitio. Preguntamos también a Colaboradores, como consulta.",
            ["en"] = "On Thursday night, no amplified sound anywhere. We ask Colaboradores too, for advice.",
        }) { AlsoAsks = IndicativeAudience.Colaboradores },
    ])
    { Drafted = -88, Announced = -73, Opened = -72 };

    public static readonly AssemblyPlan Later = new("assembly:later", 190, "Por decidir", new()
    {
        ["es"] = "Hablamos de cómo fue el evento y de quién sigue en la junta.",
    },
    [
        new("") { Role = "Treasurer" },
        new("", new() { ["es"] = "Uso del nombre de la asociación" }, new()
        {
            ["es"] = "Pendiente: el grupo de estatutos trae el texto antes del verano.",
        }),
    ])
    { Drafted = -74 };

    public static readonly IReadOnlyList<AssemblyPlan> All = [First, Second, Extraordinary, Next, Later];
}
