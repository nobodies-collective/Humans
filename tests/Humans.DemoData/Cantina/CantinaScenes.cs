using Humans.Cantina.Contracts;
using Humans.Cantina.Services;
using Humans.DemoData.People;
using Humans.DemoData.Shifts;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Cantina;

/// <summary>Whoever takes a shift this year says what they eat. A few would rather not, and some never answer.</summary>
internal static class CantinaScenes
{
    private static readonly string[] Diets = ["Omnivore", "Vegetarian", "Vegan", "Omnivore", "Pescatarian", "Other"];

    public static readonly IReadOnlyList<Scene> All =
    [
        .. SignupPlans.All.Where(signup => !signup.Rota.IsLastYear && signup.Person.Number % 5 != 4)
            .GroupBy(signup => signup.Person)
            .Select(signups => new Scene(signups.Min(signup => signup.On), "People say what they eat", world => AnswerAsync(world, signups.Key))
            {
                Time = new LocalTime(23, 30),
            }),
    ];

    private static Task AnswerAsync(World world, Character character) => world.AsAsync(world.Cast[character.Role], async services =>
    {
        var id = world.Cast[character.Role].Id;
        var dietary = services.GetRequiredService<IDietaryProfileManagement>();
        var n = character.Number;
        var diet = Diets[n % Diets.Length];
        var refusal = n % 13 == 0
            ? await dietary.DeclineAsync(id)
            : await dietary.SaveAsync(id, new DietaryProfileInfo(id, diet,
                n % 7 == 0 ? ["Peanut", "Other"] : [], n % 7 == 0 ? "Kiwi" : null,
                n % 8 == 0 ? ["Lactose"] : [], null,
                DietaryPreferenceOtherText: n % 4 == 1 ? "Raw food only" : "Halal"));
        World.Require(refusal is null, $"{character.Burner} could not say what they eat: {refusal}");
    });
}
