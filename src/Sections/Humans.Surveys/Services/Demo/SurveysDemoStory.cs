using Humans.Base.Demo;
using Humans.Surveys.Contracts;
using Humans.Surveys.Domain;

namespace Humans.Surveys.Services.Demo;

internal sealed class SurveysDemoStory(SurveyService surveys, SurveysCaller caller) : IDemoStory
{
    private const string KeyPrefix = "surveys:survey:";

    public DemoStoryKey Key => new("surveys");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (!await caller.ManagesAsync(world.ActorUserId, ct))
        {
            world.Report("surveys: initiating actor no longer manages surveys; demo surveys were skipped.");
            return;
        }
        foreach (var state in new[] { "draft", "open" })
        {
            await world.EnsureAsync($"{KeyPrefix}{state}",
                async (id, token) => await surveys.GetForEditAsync(id, token) is not null,
                async (id, token) =>
                {
                    var saved = await surveys.CreateAsync(BuildInput(id), world.ActorUserId, id, token);
                    saved.RequireSuccess();
                    var surveyId = saved.SurveyId!.Value;
                    if (string.Equals(state, "open", StringComparison.Ordinal)
                        && (await surveys.GetForEditAsync(surveyId, token))?.Status == SurveyStatus.Draft)
                    {
                        var opened = await surveys.OpenAsync(surveyId, world.ActorUserId, token);
                        if (!opened.Succeeded)
                            throw new InvalidOperationException($"Could not open demo survey: {opened.Refusal}");
                    }
                    return surveyId;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var manages = await caller.ManagesAsync(world.ActorUserId, ct);
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            if (!manages)
            {
                await world.MarkLeftBehindAsync(key, "Initiating actor no longer manages surveys.", ct);
                continue;
            }
            var survey = await surveys.GetForEditAsync(id, ct);
            if (survey is not null && survey.Status != SurveyStatus.Closed)
            {
                var closed = await surveys.CloseAsync(id, world.ActorUserId, ct);
                if (!closed.Succeeded)
                {
                    await world.MarkLeftBehindAsync(key, $"closing refused: {closed.Refusal}", ct);
                    continue;
                }
            }
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private static SurveyEditInput BuildInput(Guid id)
    {
        var empty = LocalizedText.Empty;
        return new SurveyEditInput(
            Localize("Demo community priorities", "Prioridades comunitarias de demo", "Demo-Gemeinschaftsprioritäten",
                "Priorità comunitarie demo", "Priorités collectives de démo", "Prioritats comunitàries de demo", "Demo-gemeenschapsprioriteiten"),
            Localize("An invented survey for the demo. Rank the community projects.",
                "Encuesta ficticia para la demo. Ordena los proyectos comunitarios.",
                "Eine erfundene Umfrage für die Demo. Ordne die Gemeinschaftsprojekte.",
                "Un sondaggio fittizio per la demo. Ordina i progetti comunitari.",
                "Un sondage fictif pour la démo. Classez les projets collectifs.",
                "Enquesta fictícia per a la demo. Ordena els projectes comunitaris.",
                "Een fictieve enquête voor de demo. Rangschik de gemeenschapsprojecten."),
            Localize("Thank you for trying this demo survey.", "Gracias por probar esta encuesta de demo.",
                "Danke, dass du diese Demo-Umfrage ausprobiert hast.", "Grazie per aver provato questo sondaggio demo.",
                "Merci d’avoir essayé ce sondage de démo.", "Gràcies per provar aquesta enquesta de demo.",
                "Bedankt voor het uitproberen van deze demo-enquête."),
            empty, empty, "en", true, null, null, null, null, null, $"demo-community-{id:N}",
            [
                new QuestionInput(null, 1, 1, SurveyQuestionType.RankedChoice,
                    Localize("Which projects should we prioritise?", "¿Qué proyectos deberíamos priorizar?",
                        "Welche Projekte sollten wir priorisieren?", "A quali progetti dovremmo dare la priorità?",
                        "Quels projets devrions-nous privilégier ?", "Quins projectes hauríem de prioritzar?",
                        "Welke projecten moeten we prioriteit geven?"),
                    empty, true, null, null, empty, empty, null,
                    [
                        new OptionInput(null, 1, "shade", Localize("More shade", "Más sombra", "Mehr Schatten", "Più ombra",
                            "Plus d’ombre", "Més ombra", "Meer schaduw")),
                        new OptionInput(null, 2, "kitchen", Localize("Shared kitchen", "Cocina comunitaria", "Gemeinschaftsküche",
                            "Cucina comune", "Cuisine collective", "Cuina comunitària", "Gemeenschappelijke keuken")),
                        new OptionInput(null, 3, "workshops", Localize("Community workshops", "Talleres comunitarios",
                            "Gemeinschaftsworkshops", "Laboratori comunitari", "Ateliers collectifs", "Tallers comunitaris", "Gemeenschapsworkshops")),
                    ], RankedSettings: RankedQuestionSettings.Default),
                new QuestionInput(null, 2, 1, SurveyQuestionType.LongText,
                    Localize("What would you add?", "¿Qué añadirías?", "Was würdest du hinzufügen?", "Cosa aggiungeresti?",
                        "Qu’ajouteriez-vous ?", "Què hi afegiries?", "Wat zou je toevoegen?"),
                    empty, false, null, null, empty, empty, null, []),
            ]);
    }

    private static LocalizedText Localize(string en, string es, string de, string it, string fr, string ca, string nl) =>
        new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = en,
            ["es"] = es,
            ["de"] = de,
            ["it"] = it,
            ["fr"] = fr,
            ["ca"] = ca,
            ["nl"] = nl,
        });
}
