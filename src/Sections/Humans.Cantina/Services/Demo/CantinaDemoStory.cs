using System.Globalization;
using Humans.Base.Demo;
using Humans.Cantina.Contracts;
using Humans.Cantina.Domain;

namespace Humans.Cantina.Services.Demo;

/// <summary>
/// What the cast's volunteers eat. Who is on site comes from Shifts' story, so together they fill the roster: every
/// diet, allergy and intolerance, the free-text ones, some who declined and some who never answered.
/// </summary>
internal sealed class CantinaDemoStory(IDietaryProfileManagement dietary) : IDemoStory
{
    private const string KeyPrefix = "cantina:dietary:";

    /// <summary>Repeats through the crowd: most people eat everything or nearly, and a few plates need care.</summary>
    private static readonly IReadOnlyList<Answer?> Answers =
    [
        null,
        new("Omnivore"),
        new("Vegetarian"),
        new("Vegan"),
        new("Omnivore") { Intolerances = ["Gluten"] },
        new("Vegetarian") { Intolerances = ["Lactose"] },
        Answer.Declined,
        new("Pescatarian"),
        new("Omnivore") { Allergies = ["Peanut"] },
        null,
        new("Vegan") { Allergies = ["Tree nut", "Sesame"] },
        new("Omnivore"),
        new("Omnivore") { Allergies = [DietaryOptions.OtherOption], AllergyOther = "Kiwi and strawberries" },
        new("Vegetarian"),
        new("Omnivore") { Intolerances = [DietaryOptions.OtherOption], IntoleranceOther = "Onion and garlic" },
        new("Pescatarian") { Allergies = ["Shellfish"] },
        // Allergies without a preference still count as unanswered.
        new(null) { Allergies = ["Egg"] },
        new("Vegan") { Allergies = ["Soy", "Wheat/Gluten"], Intolerances = ["Histamine"] },
        new("Omnivore") { Allergies = ["Dairy", "Egg"] },
    ];

    public DemoStoryKey Key => new("cantina");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var number in Enumerable.Range(1, DemoCast.Size).Where(DemoCast.IsActiveVolunteer))
        {
            if (Answers[number % Answers.Count] is not { } answer || !crowd.TryGetValue(DemoCast.HumanKey(number), out var userId))
                continue;
            await world.EnsureAsync(
                string.Create(CultureInfo.InvariantCulture, $"{KeyPrefix}{number:D3}"),
                async (id, token) => await dietary.GetDietaryProfileAsync(id, token) is not null,
                async (_, token) =>
                {
                    // An answer someone gave on this person's behalf stays theirs.
                    if (await dietary.GetDietaryProfileAsync(userId, token) is null)
                        await AnswerAsync(userId, answer, token);
                    return userId;
                }, ct);
        }
    }

    /// <summary>The cast's own purge erases the answers with the people.</summary>
    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, _) in await world.MadeAsync(KeyPrefix, ct))
            await world.MarkRetiredAsync(key, ct);
    }

    private async Task AnswerAsync(Guid userId, Answer answer, CancellationToken ct)
    {
        var refusal = answer == Answer.Declined
            ? await dietary.DeclineAsync(userId, ct)
            : await dietary.SaveAsync(userId, new DietaryProfileInfo(userId, answer.Preference, answer.Allergies, answer.AllergyOther,
                answer.Intolerances, answer.IntoleranceOther), ct);
        if (refusal is not null)
            throw new InvalidOperationException($"Could not save a demo food answer: {refusal}");
    }

    private sealed record Answer(string? Preference)
    {
        public static readonly Answer Declined = new(Preference: null);

        public IReadOnlyList<string> Allergies { get; init; } = [];
        public string? AllergyOther { get; init; }
        public IReadOnlyList<string> Intolerances { get; init; } = [];
        public string? IntoleranceOther { get; init; }
    }
}
