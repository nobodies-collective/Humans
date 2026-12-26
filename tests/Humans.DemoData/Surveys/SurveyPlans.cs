using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Surveys.Contracts;
using Humans.Surveys.Domain;

namespace Humans.DemoData.Surveys;

/// <summary>
/// A survey <paramref name="Maker"/> writes on <paramref name="Day"/>. The days after that say how far it got: sent in,
/// given back or opened, and closed.
/// </summary>
internal sealed record SurveyPlan(string Key, int Day, string Maker, Texts Title, Texts Intro, Question[] Questions)
{
    public Texts Thanks { get; init; } = [];
    public string Language { get; init; } = "en";

    public SurveyAudienceType? Audience { get; init; }
    public string? Team { get; init; }

    /// <summary>The working group that asks, by its key.</summary>
    public string? Group { get; init; }
    public string? Slug { get; init; }
    public bool AllowsAnonymous { get; init; }
    public bool IsVote { get; init; }
    public bool IsShared { get; init; }

    /// <summary>Null when whoever looks after the surveys opens it without being asked.</summary>
    public int? Submitted { get; init; }
    public (int Day, string Why)? GivenBack { get; init; }
    public int? Opened { get; init; }
    public (int? From, int Until)? Window { get; init; }

    /// <summary>How many of every hundred invited people answer.</summary>
    public int Share { get; init; }

    /// <summary>People without an account who answer on the public link.</summary>
    public int Visitors { get; init; }

    /// <summary>A ranked choice that turned out to be impossible, after the votes were counted.</summary>
    public (int Day, string Choice)? StruckOut { get; init; }
}

internal sealed record Question(int Page, SurveyQuestionType Type, Texts Prompt)
{
    public Texts Help { get; init; } = [];
    public bool IsRequired { get; init; }
    public Choice[] Choices { get; init; } = [];

    /// <summary>The rows of a grid. Its <see cref="Choices"/> are the columns.</summary>
    public Row[] Rows { get; init; } = [];
    public bool TakesSeveral { get; init; }

    /// <summary>What one and five stars mean, and how often each number of stars is given.</summary>
    public (Texts Low, Texts High, int[] Weights)? Stars { get; init; }

    /// <summary>Only asked after this choice at the question with this place in the survey.</summary>
    public (int Question, string Choice)? OnlyAfter { get; init; }

    /// <summary>Asks for a few words after this choice.</summary>
    public (string Choice, Texts Prompt)? Why { get; init; }

    /// <summary>How people rank, one after the other: best first, <c>=</c> between equals and <c>!</c> for no.</summary>
    public string[] Ballots { get; init; } = [];

    /// <summary>What people write, each time by the next person who answers in that language.</summary>
    public (string Language, string Text)[] Said { get; init; } = [];
}

/// <summary>
/// One answer to pick. <paramref name="Weight"/> says how often it is picked, next to the others; for a question that
/// takes several, out of ten.
/// </summary>
internal sealed record Choice(string Value, Texts Label, int Weight = 1)
{
    /// <summary>Goes with none of the others.</summary>
    public bool IsAlone { get; init; }
}

/// <summary>One row of a grid. <paramref name="Weights"/> say how often each column is picked.</summary>
internal sealed record Row(string Value, Texts Label, params int[] Weights);

/// <summary>
/// Two years of asking: a long one after the event, two votes, a few small ones, and the ones that are still being
/// written, waiting or open.
/// </summary>
internal static class SurveyPlans
{
    private const SurveyQuestionType One = SurveyQuestionType.SingleChoice;
    private const SurveyQuestionType Several = SurveyQuestionType.MultiChoice;
    private const SurveyQuestionType Short = SurveyQuestionType.ShortText;
    private const SurveyQuestionType Long = SurveyQuestionType.LongText;
    private const SurveyQuestionType Rating = SurveyQuestionType.Rating;
    private const SurveyQuestionType Grid = SurveyQuestionType.Grid;
    private const SurveyQuestionType Information = SurveyQuestionType.Information;
    private const SurveyQuestionType Ranked = SurveyQuestionType.RankedChoice;

    public static readonly IReadOnlyList<SurveyPlan> All =
    [
        new("after", -346, "consent-lead",
            Say("How was it for you?", "¿Qué tal lo pasaste?", "Com t'ha anat?", "Comment c'était pour toi ?"),
            Say("Five minutes, three pages. We read **every** answer before we plan the next one.",
                "Cinco minutos, tres páginas. Leemos **todas** las respuestas antes de preparar la próxima edición.",
                "Cinc minuts, tres pàgines. Llegim **totes** les respostes abans de preparar la propera edició.",
                "Cinq minutes, trois pages. Nous lisons **toutes** les réponses avant de préparer la prochaine édition."),
            AfterTheEvent())
        {
            Thanks = Say("Thank you. Go and wash your tent.", "Gracias. Ahora, a lavar la tienda.", "Gràcies. Ara, a rentar la tenda.", "Merci. Va laver ta tente maintenant."),
            Audience = SurveyAudienceType.AllActiveMembers, Slug = "how-was-it", AllowsAnonymous = true, IsShared = true,
            Opened = -344, Window = (null, -316), Share = 82, Visitors = 3,
        },
        new("neighbours", -338, "site-lead",
            Say(es: "Vecinas y vecinos: ¿cómo fue la semana?"),
            Say(es: "Somos la gente del terreno de al lado. No hace falta poner el nombre."),
            [
                new(1, Rating, Say(es: "¿Cómo de tranquila fue la semana?")) { IsRequired = true, Stars = (Say(es: "Nada tranquila"), Say(es: "Ni nos enteramos"), [0, 1, 3, 4, 2]) },
                new(1, Several, Say(es: "¿Qué os molestó?"))
                {
                    Choices = [new("music", Say(es: "La música de noche"), 5), new("cars", Say(es: "Los coches en el camino"), 4), new("dust", Say(es: "El polvo"), 3), new("nothing", Say(es: "Nada"), 2) { IsAlone = true }],
                },
                new(1, Long, Say(es: "¿Qué tendríamos que hacer distinto?"))
                {
                    Said =
                    [
                        ("es", "Avisad del día que llegan los camiones, que no podíamos salir con el tractor."),
                        ("es", "La última noche se oía hasta la ermita. Las otras, nada."),
                        ("es", "Mi madre pregunta si el año que viene hay visita guiada otra vez."),
                        ("es", "Regad el camino, por favor. La ropa tendida acabó marrón."),
                        ("es", "Nada. Dejasteis el campo más limpio que antes."),
                    ],
                },
            ])
        {
            Thanks = Say(es: "Gracias. Os invitamos a un café."),
            Language = "es", Slug = "vecinos", AllowsAnonymous = true, Opened = -336, Window = (null, -306), Visitors = 9,
        },
        new("gate-shifts", -304, "gate-lead",
            Say("Gate: how long is too long?", "Puerta: ¿cuánto es demasiado?"),
            Say("Only for the gate crew. We see who says what, so we can talk about it."),
            [
                new(1, One, Say("How long should a night shift be?", "¿Cuánto debería durar un turno de noche?"))
                {
                    IsRequired = true,
                    Choices = [new("4", Say("Four hours", "Cuatro horas"), 6), new("6", Say("Six hours", "Seis horas"), 3), new("8", Say("Eight hours, with a nap", "Ocho horas, con siesta"), 1)],
                    Why = ("8", Say("Why so long?", "¿Por qué tanto?")),
                    Said = [("en", "Because I get into it after hour three."), ("es", "Prefiero una noche larga que tres cortas.")],
                },
                new(1, Grid, Say("Which nights could you do?", "¿Qué noches podrías?"))
                {
                    TakesSeveral = true,
                    Choices = [new("early", Say("Until two", "Hasta las dos")), new("late", Say("From two", "Desde las dos"))],
                    Rows = [new("first", Say("Opening night", "La noche de apertura"), 6, 2), new("middle", Say("The middle nights", "Las noches de en medio"), 5, 5), new("last", Say("The last night", "La última noche"), 3, 1)],
                },
                new(1, Short, Say("Who would you like to share a shift with?", "¿Con quién te gustaría compartir turno?"))
                {
                    Said = [("en", "Anybody who brings coffee"), ("es", "Con Dusty Fox"), ("de", "Mit jemandem, der Spanisch spricht"), ("fr", "Peu importe, si on rit"), ("ca", "Amb qui porti galetes")],
                },
            ])
        {
            Audience = SurveyAudienceType.Team, Team = TeamPlans.Gate, Submitted = -303, Opened = -302, Window = (null, -290), Share = 85,
        },
        new("week", -263, NamedPeople.Secretary,
            Say("Which week do we meet next year?", "¿Qué semana nos vemos el año que viene?", "Quina setmana ens trobem l'any vinent?"),
            Say("A binding vote of the Asociados. Rank as many weeks as you like; say no to one that is impossible for you.",
                "Votación vinculante de las personas asociadas. Ordena las semanas que quieras y di que no a la que te resulte imposible.",
                "Votació vinculant de les persones associades. Ordena les setmanes que vulguis i digues que no a la que et sigui impossible."),
            [
                new(1, Ranked, Say("Put the weeks in order", "Ordena las semanas", "Ordena les setmanes"))
                {
                    IsRequired = true,
                    Choices =
                    [
                        new("same", Say("The same week as this year", "La misma semana que este año", "La mateixa setmana que enguany")),
                        new("earlier", Say("Two weeks earlier", "Dos semanas antes", "Dues setmanes abans")),
                        new("later", Say("Two weeks later", "Dos semanas después", "Dues setmanes després")),
                        new("harvest", Say("After the harvest", "Después de la cosecha", "Després de la collita")),
                    ],
                    Ballots =
                    [
                        "later same harvest earlier", "later harvest earlier same", "same later earlier !harvest", "later same earlier=harvest", "later earlier same !harvest",
                        "harvest later same", "same earlier later harvest", "later harvest same", "same=later earlier",
                    ],
                },
            ])
        {
            Thanks = Say("Your vote is in. Nobody can see it before the vote closes.", "Tu voto está dentro. Nadie lo ve hasta que se cierre la votación.", "El teu vot ja hi és. Ningú no el veu fins que es tanqui la votació."),
            Audience = SurveyAudienceType.Asociados, IsVote = true, Submitted = -261, Opened = -259, Window = (null, -245), Share = 90,
            StruckOut = (-241, "later"),
        },
        new("first-day", -90, "ohana-lead",
            Say("What do you wish somebody had told you?", "¿Qué te habría gustado saber?"),
            Say("The Welcome guide group is writing one short guide. Three questions help us pick what goes in.",
                "El grupo de la guía de bienvenida escribe una guía corta. Con tres preguntas nos ayudas a elegir."),
            [
                new(1, One, Say("Where did you look for answers?", "¿Dónde buscaste respuestas?"))
                {
                    IsRequired = true,
                    Choices =
                    [
                        new("friend", Say("I asked a friend", "Pregunté a alguien"), 6), new("site", Say("On the website", "En la web"), 3),
                        new("chat", Say("In a chat group", "En un grupo de chat"), 4), new("nowhere", Say("Nowhere, I just came", "En ningún sitio, vine sin más"), 2),
                    ],
                },
                new(1, Several, Say("What was hard to find out?", "¿Qué costó averiguar?"))
                {
                    Choices =
                    [
                        new("bring", Say("What to bring", "Qué llevar"), 7), new("arrive", Say("How to get there", "Cómo llegar"), 5),
                        new("barrio", Say("What a barrio is", "Qué es un barrio"), 6), new("money", Say("Why nothing is for sale", "Por qué no se vende nada"), 3),
                        new("sleep", Say("Where it is quiet at night", "Dónde se duerme tranquilo"), 4),
                    ],
                },
                new(2, Long, Say("Tell us in your own words", "Cuéntanoslo con tus palabras"))
                {
                    Said =
                    [
                        ("en", "That it gets cold. Really cold. I slept in three jumpers."), ("en", "Nobody told me that you have to carry your own water from the gate."),
                        ("en", "What to say when somebody gives me something."), ("es", "Que no hace falta saber hacer nada para ayudar."), ("es", "Que el autobús para a cuatro kilómetros."),
                        ("de", "Dass man auch einfach mal nichts tun darf."), ("fr", "Qu'il n'y a pas de réseau. J'aurais prévenu ma mère."), ("nl", "Dat je lampjes op je fiets nodig hebt."),
                        ("it", "Che il caffè bisogna portarselo."), ("ca", "Que tothom ha estat nou algun any."),
                    ],
                },
            ])
        {
            Audience = SurveyAudienceType.ShiftParticipants, Group = "welcome-guide", Slug = "first-day", AllowsAnonymous = true, Submitted = -89, Opened = -88, Window = (null, -76), Share = 60,
        },
        new("night", -89, NamedPeople.Keen,
            Say("Who is awake at four?"), Say("I want to know who else is still up, so we can put the kettle on together."),
            [
                new(1, One, Say("Are you usually awake at four?")) { IsRequired = true, Choices = [new("yes", Say("Yes")), new("no", Say("No")), new("still", Say("Still, not already"))] },
                new(1, Short, Say("Your name, and where your tent is")) { IsRequired = true },
            ])
        {
            Audience = SurveyAudienceType.AllActiveMembers, Submitted = -88,
            GivenBack = (-86, "Lovely idea. Please don't ask where people sleep: everybody who reads the answers would know. Ask where to put the kettle, and send it again."),
        },
        new("workshops", -79, NamedPeople.Volunteer, Workshops.Title, Workshops.Intro, Workshops.Questions)
        {
            Thanks = Workshops.Thanks, Language = "es",
            Audience = SurveyAudienceType.AllActiveMembers, Slug = "workshops", AllowsAnonymous = true, IsShared = true, Submitted = -78, Opened = -77, Window = (null, -52), Share = 34, Visitors = 2,
        },
        new("art", -80, NamedPeople.Secretary,
            Say("Where does the art money go?", "¿A dónde va el dinero del arte?", "On van els diners de l'art?"),
            Say("Four proposals, money for two of them. The first two in the count get it.", "Cuatro propuestas y dinero para dos. Se lo llevan las dos primeras.", "Quatre propostes i diners per a dues. Se'ls emporten les dues primeres."),
            [
                new(1, Information, Say("The four proposals", "Las cuatro propuestas", "Les quatre propostes"))
                {
                    Help = Say("- **The Listening Tree**: speak into a root, hear it in a branch\n- **Tide**: two hundred bottles that move like the sea\n- **Kitchen Choir**: pans, pipes and anybody who wants to hit them\n- **Paper Moon**: a lantern as big as a van",
                        "- **El árbol que escucha**: habla a una raíz y se oye en una rama\n- **Marea**: doscientas botellas que se mueven como el mar\n- **Coro de cocina**: ollas, tubos y quien quiera golpearlos\n- **Luna de papel**: un farol del tamaño de una furgoneta",
                        "- **L'arbre que escolta**: parla a una arrel i se sent en una branca\n- **Marea**: dues-centes ampolles que es mouen com el mar\n- **Cor de cuina**: olles, tubs i qui els vulgui colpejar\n- **Lluna de paper**: un fanal gran com una furgoneta"),
                },
                new(1, Ranked, Say("Put the proposals in order", "Ordena las propuestas", "Ordena les propostes"))
                {
                    IsRequired = true,
                    Choices =
                    [
                        new("tree", Say("The Listening Tree", "El árbol que escucha", "L'arbre que escolta")), new("tide", Say("Tide", "Marea", "Marea")),
                        new("choir", Say("Kitchen Choir", "Coro de cocina", "Cor de cuina")), new("moon", Say("Paper Moon", "Luna de papel", "Lluna de paper")),
                    ],
                    Ballots = ["tree tide choir moon", "moon tree=tide", "choir tree tide", "tide tree !choir", "tree moon"],
                },
            ])
        {
            Audience = SurveyAudienceType.Asociados, IsVote = true, Submitted = -78, Opened = -76, Window = (null, -62), Share = 55,
        },
        new("arrival", -74, "site-lead",
            Say("When do you arrive, and in what?", "¿Cuándo llegas, y en qué?"),
            Say("So we know how many cars the field has to hold.", "Para saber cuántos coches tiene que aguantar el campo."),
            [
                new(1, One, Say("When do you arrive?", "¿Cuándo llegas?"))
                {
                    IsRequired = true,
                    Choices = [new("before", Say("Before the gate opens", "Antes de que abra la puerta")), new("first", Say("The first day", "El primer día")), new("later", Say("Later", "Más tarde"))],
                },
                new(1, One, Say("In what?", "¿En qué?"))
                {
                    IsRequired = true,
                    Choices = [new("bus", Say("The bus", "El autobús")), new("car", Say("A car", "Un coche")), new("van", Say("A van or a camper", "Una furgoneta o autocaravana")), new("bike", Say("A bicycle", "Una bici"))],
                    Why = ("van", Say("How long is it, in metres?", "¿Cuánto mide, en metros?")),
                },
            ])
        {
            Audience = SurveyAudienceType.TicketHolders, Submitted = -73,
        },
        new("table", -73, "person-062",
            Say(fr: "Un grand repas commun le dernier soir, avec une seule table pour tout le monde : est-ce que ça te tente, et est-ce que tu pourrais aider à l'organiser ?"),
            Say(fr: "Une table de quatre-vingts mètres. J'ai déjà les nappes."),
            [
                new(1, One, Say(fr: "Tu viendrais ?")) { IsRequired = true, Choices = [new("yes", Say(fr: "Oui")), new("maybe", Say(fr: "Ça dépend de ce qu'on mange")), new("no", Say(fr: "Non"))] },
                new(1, Several, Say(fr: "Tu pourrais aider à quoi ?")) { Choices = [new("cook", Say(fr: "Cuisiner")), new("carry", Say(fr: "Porter des tables")), new("wash", Say(fr: "Faire la vaisselle"))] },
            ])
        {
            Language = "fr", Audience = SurveyAudienceType.AllActiveMembers, Submitted = -72,
        },
        new("next", -92, "consent-lead",
            Say("How was it for you, this time?", "¿Qué tal lo pasaste esta vez?"),
            Say("Five minutes, two pages. Not sent yet: we still have to agree on the questions.", "Cinco minutos, dos páginas."),
            [
                new(1, Rating, Say("How was it for you?", "¿Qué tal lo pasaste?")) { IsRequired = true, Stars = (Say("Hard", "Duro"), Say("Wonderful", "Maravilloso"), []) },
                new(2, Long, Say("Did we fix what you told us last year?")),
            ])
        {
            Audience = SurveyAudienceType.AllActiveMembers, AllowsAnonymous = true, Window = (10, 40),
            Thanks = Say("Thank you. We read every word before we plan the next one.", "Gracias. Lo leemos todo antes de planear el siguiente."),
        },
        new("playlist", -75, "person-107", Say("Songs for taking the shade down"), Say("Because last year it was the same song eleven times."), []),
    ];

    /// <summary>What the assistant says about the wording of "next", in the shape the app asks for.</summary>
    public const string Opinion = """
        {
          "title": { "findings": [], "rewrite": null },
          "introduction": { "findings": [], "rewrite": null },
          "questions": [
            { "number": 1, "hears": "One mark for the whole event.", "findings": [], "offPurpose": null, "rewrite": null },
            {
              "number": 2,
              "hears": "I told you something last year. Is it better now?",
              "findings": [{ "code": "assumption", "why": "People who came for the first time told you nothing last year." }],
              "offPurpose": null,
              "rewrite": {
                "type": "long_text", "prompt": "What is still not right?", "helpText": "Whether or not you told us before.", "required": false,
                "options": [], "ratingMin": null, "ratingMax": null, "ratingMinLabel": null, "ratingMaxLabel": null
              }
            }
          ]
        }
        """;

    private static Question[] AfterTheEvent() =>
    [
        new(1, Information, Say("Before you start", "Antes de empezar", "Abans de començar", "Avant de commencer"))
        {
            Help = Say("You choose whether your name goes with your answers. If something bad happened to you, please don't write it here: call the **Consent team**, day or night.",
                "Tú decides si tu nombre acompaña a tus respuestas. Si te pasó algo malo, no lo escribas aquí: llama al **equipo de Consentimiento**, de día o de noche.",
                "Tu decideixes si el teu nom acompanya les respostes. Si t'ha passat alguna cosa dolenta, no ho escriguis aquí: truca a l'**equip de Consentiment**, de dia o de nit.",
                "Tu choisis si ton nom accompagne tes réponses. S'il t'est arrivé quelque chose de grave, ne l'écris pas ici : appelle l'**équipe Consentement**, jour et nuit."),
        },
        new(1, One, Say("Was it your first time?", "¿Era tu primera vez?", "Era la teva primera vegada?", "C'était ta première fois ?"))
        {
            IsRequired = true,
            Choices =
            [
                new("first", Say("Yes, the first", "Sí, la primera", "Sí, la primera", "Oui, la première"), 5),
                new("second", Say("The second", "La segunda", "La segona", "La deuxième"), 3),
                new("more", Say("I stopped counting", "Ya he perdido la cuenta", "Ja he perdut el compte", "Je ne compte plus"), 3),
            ],
        },
        new(1, Rating, Say("How was it for you?", "¿Qué tal lo pasaste?", "Com t'ha anat?", "Comment c'était pour toi ?"))
        {
            IsRequired = true, Stars = (Say("Hard", "Duro", "Dur", "Dur"), Say("Wonderful", "Maravilloso", "Meravellós", "Merveilleux"), [1, 1, 3, 8, 9]),
        },
        new(2, Several, Say("What did you do, apart from dancing?", "¿Qué hiciste, aparte de bailar?", "Què vas fer, a part de ballar?", "Qu'est-ce que tu as fait, à part danser ?"))
        {
            Choices =
            [
                new("shift", Say("Shifts", "Turnos", "Torns", "Des créneaux"), 8),
                new("build", Say("Building it up or taking it down", "Montar o desmontar", "Muntar o desmuntar", "Monter ou démonter"), 4),
                new("barrio", Say("Cooked or cleaned for a barrio", "Cocinar o limpiar en un barrio", "Cuinar o netejar en un barri", "Cuisiner ou nettoyer dans un barrio"), 6),
                new("art", Say("Made something for others to look at", "Hacer algo para que lo vieran otros", "Fer alguna cosa perquè la veiessin altres", "Créer quelque chose pour les autres"), 3),
                new("nothing", Say("Not yet", "Todavía nada", "Encara res", "Rien encore"), 2) { IsAlone = true },
            ],
            Why = ("nothing", Say("What would have helped you join in?", "¿Qué te habría ayudado a participar?", "Què t'hauria ajudat a participar?", "Qu'est-ce qui t'aurait aidé à participer ?")),
            Said =
            [
                ("en", "Somebody asking me. I was too shy to just walk up to a crew."), ("en", "A list on paper. My phone was dead by Tuesday."), ("es", "Saber a quién preguntar el primer día."), ("de", "Eine Liste am Eingang: hier wird heute Hilfe gebraucht."),
                ("fr", "Des créneaux plus courts."), ("nl", "Een taak van een half uur, om te proberen."), ("it", "Qualcuno che parlasse italiano."), ("ca", "Un torn compartit amb algú que ja en sàpiga."),
            ],
        },
        new(2, Grid, Say("How well did these work?", "¿Qué tal funcionó esto?", "Com va funcionar això?", "Est-ce que ça a bien marché ?"))
        {
            Choices =
            [
                new("badly", Say("Badly", "Mal", "Malament", "Mal")), new("ok", Say("All right", "Bien", "Bé", "Correct")),
                new("well", Say("Very well", "Muy bien", "Molt bé", "Très bien")), new("unused", Say("Didn't need it", "No lo usé", "No ho vaig fer servir", "Pas utilisé")),
            ],
            Rows =
            [
                new("arrival", Say("Arriving and the gate", "La llegada y la puerta", "L'arribada i la porta", "L'arrivée et l'entrée"), 1, 4, 9, 0),
                new("water", Say("Drinking water", "El agua para beber", "L'aigua per beure", "L'eau potable"), 6, 6, 2, 0),
                new("shade", Say("Shade", "La sombra", "L'ombra", "L'ombre"), 5, 5, 3, 1),
                new("toilets", Say("Toilets", "Los baños", "Els lavabos", "Les toilettes"), 3, 8, 3, 0),
                new("quiet", Say("The quiet area at night", "La zona tranquila de noche", "La zona tranquil·la de nit", "La zone calme la nuit"), 4, 4, 3, 4),
                new("welfare", Say("The welfare tent", "La carpa de bienestar", "La carpa de benestar", "La tente bien-être"), 0, 2, 5, 8),
            ],
        },
        new(2, Long, Say("What do you wish somebody had told you before you came?", "¿Qué te habría gustado saber antes de venir?", "Què t'hauria agradat saber abans de venir?", "Qu'est-ce que tu aurais aimé savoir avant de venir ?"))
        {
            OnlyAfter = (1, "first"),
            Said =
            [
                ("en", "Bring your own cup. I drank out of a shoe."), ("en", "That nobody minds if you go to bed at ten."), ("es", "Que se puede llegar en tren y alguien te recoge."),
                 ("es", "Que de noche refresca muchísimo."), ("de", "Dass es keine Mülleimer gibt."), ("fr", "Que le bus s'arrête au village."),
                ("it", "Che la polvere entra ovunque."), ("nl", "Neem twee zaklampen mee."), ("ca", "Que els horaris són una suggerència."),
            ],
        },
        new(3, Ranked, Say("Where should we put our energy next year?", "¿Dónde ponemos la energía el año que viene?", "On posem l'energia l'any vinent?", "Où mettre notre énergie l'année prochaine ?"))
        {
            Help = Say("Drag the most important one to the top.", "Arrastra lo más importante arriba.", "Arrossega el més important a dalt.", "Fais glisser le plus important en haut."),
            Choices =
            [
                new("shade", Say("More shade", "Más sombra", "Més ombra", "Plus d'ombre")), new("water", Say("Water closer to the barrios", "Agua más cerca de los barrios", "Aigua més a prop dels barris", "De l'eau plus près des barrios")),
                new("quiet", Say("A quieter place to sleep", "Un sitio más tranquilo para dormir", "Un lloc més tranquil per dormir", "Un endroit plus calme pour dormir")),
                new("bus", Say("A bus from the station", "Un autobús desde la estación", "Un autobús des de l'estació", "Un bus depuis la gare")), new("art", Say("More money for art", "Más dinero para arte", "Més diners per a art", "Plus d'argent pour l'art")),
            ],
            Ballots =
            [
                "water shade quiet bus art", "shade water art", "quiet water shade bus", "water shade=quiet art bus", "bus water shade", "art shade water quiet", "water bus shade", "shade=water quiet art bus",
                "water quiet", "art water bus shade quiet", "shade quiet water",
            ],
        },
        new(3, Short, Say("The week in one word", "La semana en una palabra", "La setmana en una paraula", "La semaine en un mot"))
        {
            Said =
            [
                ("en", "Dusty"), ("es", "Familia"), ("ca", "Pols"), ("de", "Endlich"), ("it", "Meraviglia"), ("fr", "Encore"), ("nl", "Thuis"), ("en", "Home"), ("es", "Polvo"), ("en", "Soft"), ("de", "Wärme"),
                ("ca", "Calma"), ("fr", "Vivant"), ("es", "Otra"), ("en", "Loud"), ("nl", "Zon"), ("it", "Insieme"), ("en", "Again"), ("en", "Glitter"), ("es", "Respirar"), ("ca", "Nosaltres"), ("de", "Staub"),
            ],
        },
        new(3, Long, Say("What should we never change?", "¿Qué no deberíamos cambiar nunca?", "Què no hauríem de canviar mai?", "Qu'est-ce qu'il ne faut jamais changer ?"))
        {
            Said =
            [
                ("en", "Somebody at the gate who says welcome home and means it."), ("es", "Que quien limpia los baños también baila en el escenario."), ("ca", "La sopa de la nit freda."),
                ("de", "Dass mich niemand gefragt hat, was ich beruflich mache."), ("it", "Il silenzio dell'alba prima dell'ultimo giorno."), ("fr", "La taille. On se croise encore."),
                ("nl", "De ijskar om zes uur 's ochtends."), ("en", "The size. I knew every face by the end."), ("es", "La asamblea al sol, aunque dure tres horas."), ("en", "The quiet tent. It saved my week."),
            ],
        },
        new(3, Long, Say("And what should be different?", "¿Y qué debería ser distinto?", "I què hauria de ser diferent?", "Et qu'est-ce qui devrait changer ?"))
        {
            Said =
            [
                ("en", "Water. Carrying it for half a kilometre in the afternoon is not a personality test."), ("es", "Más sombra en la cocina común. A las tres de la tarde no se podía estar."),
                ("ca", "Que els avisos arribin en més d'un idioma."), ("de", "Die Musik neben dem Ruhebereich. Bitte."), ("it", "Un punto dove chiedere un passaggio per tornare."),
                ("fr", "Plus de gens au démontage. Nous étions neuf à la fin."), ("nl", "Meer licht bij de toiletten."), ("en", "Say earlier who is needed for the strike, so we can book our trains."),
                ("es", "Las reuniones de turno empezaban siempre tarde."),
            ],
        },
    ];

    /// <summary>Written in every language the app speaks.</summary>
    private static class Workshops
    {
        public static readonly Texts Title = Say("What do you want to learn before we go?", "¿Qué quieres aprender antes de ir?", "Què vols aprendre abans d'anar-hi?", "Que veux-tu apprendre avant de partir ?",
            "Was willst du vorher noch lernen?", "Cosa vuoi imparare prima di partire?", "Wat wil je vooraf nog leren?");

        public static readonly Texts Intro = Say("We have a room, a kettle and four free weekends. **You** decide what we fill them with.",
            "Tenemos una sala, una tetera y cuatro fines de semana libres. **Tú** decides con qué los llenamos.", "Tenim una sala, una tetera i quatre caps de setmana lliures. **Tu** decideixes amb què els omplim.",
            "Nous avons une salle, une bouilloire et quatre week-ends libres. C'est **toi** qui décides de ce qu'on en fait.", "Wir haben einen Raum, einen Wasserkocher und vier freie Wochenenden. **Du** entscheidest, was wir daraus machen.",
            "Abbiamo una sala, un bollitore e quattro fine settimana liberi. Decidi **tu** come riempirli.", "We hebben een zaal, een waterkoker en vier vrije weekenden. **Jij** beslist wat we ermee doen.");

        public static readonly Texts Thanks = Say("Thank you! We send the dates as soon as we have them.", "¡Gracias! Mandamos las fechas en cuanto las tengamos.", "Gràcies! Enviem les dates tan bon punt les tinguem.",
            "Merci ! Nous enverrons les dates dès que possible.", "Danke! Die Termine kommen, sobald wir sie haben.", "Grazie! Mandiamo le date appena le abbiamo.", "Dank je! We sturen de data zodra we ze hebben.");

        public static readonly Question[] Questions =
        [
            new(1, Several, Say("Which of these would you come to?", "¿A cuáles vendrías?", "A quins vindries?", "Auxquels viendrais-tu ?", "Wozu würdest du kommen?", "A quali verresti?", "Naar welke zou je komen?"))
            {
                IsRequired = true,
                Choices =
                [
                    new("first-aid", Say("First aid", "Primeros auxilios", "Primers auxilis", "Premiers secours", "Erste Hilfe", "Primo soccorso", "Eerste hulp"), 7),
                    new("shade", Say("Sewing and putting up shade", "Coser y montar sombras", "Cosir i muntar ombres", "Coudre et monter de l'ombre", "Sonnensegel nähen und aufbauen", "Cucire e montare le tende da sole", "Schaduwdoeken naaien en ophangen"), 4),
                    new("cooking", Say("Cooking for a hundred", "Cocinar para cien", "Cuinar per a cent", "Cuisiner pour cent", "Kochen für hundert", "Cucinare per cento", "Koken voor honderd"), 6),
                    new("sound", Say("Sound without angry neighbours", "Sonido sin vecinos enfadados", "So sense veïns enfadats", "Du son sans fâcher les voisins", "Ton ohne wütende Nachbarn", "Suono senza vicini arrabbiati", "Geluid zonder boze buren"), 3),
                    new("consent", Say("Consent, in practice", "Consentimiento, en la práctica", "Consentiment, a la pràctica", "Le consentement, en pratique", "Konsens in der Praxis", "Il consenso, in pratica", "Consent in de praktijk"), 5),
                ],
            },
            new(1, One, Say("Where?", "¿Dónde?", "On?", "Où ?", "Wo?", "Dove?", "Waar?"))
            {
                IsRequired = true,
                Choices =
                [
                    new("person", Say("In person", "En persona", "En persona", "Sur place", "Vor Ort", "Di persona", "Ter plekke"), 5), new("online", Say("Online", "En línea", "En línia", "En ligne", "Online", "Online", "Online"), 4),
                    new("both", Say("I don't mind", "Me da igual", "M'és igual", "Peu importe", "Egal", "È uguale", "Maakt niet uit"), 3),
                ],
            },
            new(2, Long, Say("Is there something you could teach?", "¿Hay algo que podrías enseñar tú?", "Hi ha res que podries ensenyar tu?", "Y a-t-il quelque chose que tu pourrais enseigner ?", "Gibt es etwas, das du beibringen könntest?", "C'è qualcosa che potresti insegnare?", "Is er iets dat jij zou kunnen leren aan anderen?"))
            {
                Said =
                [
                    ("en", "Knots. Eleven of them, and when not to use them."), ("es", "Arreglar pinchazos de bici."), ("de", "Wie man ein Zelt im Wind aufbaut, ohne zu fluchen."), ("ca", "Fer pa en una olla."),
                    ("it", "Fare la pizza senza forno."), ("fr", "Quelques phrases en langue des signes."), ("nl", "Fietsen repareren met tie-wraps."),
                ],
            },
        ];
    }

    private static Texts Say(string? en = null, string? es = null, string? ca = null, string? fr = null, string? de = null, string? it = null, string? nl = null)
    {
        var texts = new Texts();
        foreach (var (language, text) in new[] { ("en", en), ("es", es), ("ca", ca), ("fr", fr), ("de", de), ("it", it), ("nl", nl) })
        {
            if (text is not null)
                texts[language] = text;
        }

        return texts;
    }
}
