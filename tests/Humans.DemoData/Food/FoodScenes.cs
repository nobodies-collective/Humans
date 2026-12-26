using Humans.Cantina.Contracts;
using Humans.Cantina.Services;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Food;

/// <summary>
/// What people tell the cantina: most eat everything, a few make the cook think, some would rather not say and some
/// never got round to it.
/// </summary>
internal static class FoodScenes
{
    /// <summary>Dealt out in this order, so the odd ones are as rare as they are on a real roster.</summary>
    private static readonly (string? Eats, string[] Allergies, string? OtherAllergy, string[] Intolerances, string? OtherIntolerance)[] Answers =
    [
        ("Omnivore", [], null, [], null),
        ("Vegetarian", [], null, [], null),
        ("Omnivore", [], null, ["Lactose"], null),
        ("Vegan", [], null, [], null),
        ("Omnivore", ["Peanut", "Tree nut"], null, [], null),
        ("Vegetarian", [], null, [], null),
        ("Omnivore", [], null, [], null),
        (null, [], null, [], null),
        ("Vegan", [], null, ["Gluten"], null),
        ("Pescatarian", [], null, [], null),
        ("Omnivore", [], null, [], null),
        ("Vegetarian", ["Other"], "Kiwi. Only raw ones, and only if I eat them.", [], null),
        ("Vegan", ["Soy"], null, [], null),
        ("Omnivore", ["Shellfish"], null, ["Histamine"], null),
        ("Omnivore", [], null, [], null),
        ("Vegetarian", [], null, ["Lactose", "Gluten"], null),
        ("Omnivore", ["Wheat/Gluten"], null, [], null),
        ("Vegan", [], null, ["Other"], "Cebolla cruda y ajo crudo. Cocinados, sin problema."),
        ("Pescatarian", ["Egg"], null, [], null),
        ("Vegetarian", ["Sesame", "Dairy", "Other"], "Mustard. Badly: I carry a pen, it is in the red pouch on my belt.", ["Lactose"], null),
    ];

    private static readonly IReadOnlyList<Character> Asked = [.. PeopleScenes.Everybody.Where(p =>
        p.Standing is Standing.Active && p.Joined < -76 && p.Number % 6 > 0
        && p.Role is not (NamedPeople.Suspended or NamedPeople.Rejected or NamedPeople.SecondAccount or NamedPeople.Leaving or NamedPeople.LeavingToo or NamedPeople.Gone))];

    public static readonly IReadOnlyList<Scene> All =
    [
        .. Asked.Select((person, i) => new Scene(Math.Max(person.Joined + 1, -110 + i % 39), "People say what they eat", world => AnswerAsync(world, person, i % Answers.Length))
        {
            Time = new LocalTime(16, 0).PlusMinutes(i % 60),
        }),
        new(-72, "Somebody has gone vegan", world => AnswerAsync(world, Asked[0], answer: 3)),
    ];

    private static Task AnswerAsync(World world, Character person, int answer) => world.AsAsync(world.Cast[person.Role], async services =>
    {
        var cantina = services.GetRequiredService<IDietaryProfileManagement>();
        var (me, food) = (world.Cast[person.Role].Id, Answers[answer]);
        var refusal = food.Eats is null
            ? await cantina.DeclineAsync(me)
            : await cantina.SaveAsync(me, new DietaryProfileInfo(me, food.Eats, food.Allergies, food.OtherAllergy, food.Intolerances, food.OtherIntolerance));
        World.Require(refusal is null, $"{person.Burner} could not say what they eat: {refusal}");
    });
}
