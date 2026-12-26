using System.Text.Json;
using Microsoft.Extensions.Hosting;

namespace Humans.DemoData.Telling;

/// <summary>Who and what the story has made so far, by the name the story gave it.</summary>
internal sealed class Cast
{
    private readonly Dictionary<string, Person> _people = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _things = new(StringComparer.Ordinal);

    public IReadOnlyCollection<Person> People => _people.Values;

    public IReadOnlyDictionary<string, Person> ByRole => _people;

    public IReadOnlyDictionary<string, Guid> Things => _things;

    public Person this[string role] => _people.TryGetValue(role, out var person)
        ? person
        : throw new InvalidOperationException($"The story hasn't made {role} yet.");

    public Person? Find(string role) => _people.GetValueOrDefault(role);

    public void Add(string role, Person person) => _people.Add(role, person);

    /// <summary>A <paramref name="thing"/> is named after its area, like <c>team:gate</c>.</summary>
    public Guid Id(string thing) => _things.TryGetValue(thing, out var id)
        ? id
        : throw new InvalidOperationException($"The story hasn't made {thing} yet.");

    public bool IsKnown(Guid id) => _things.ContainsValue(id);

    public void Add(string thing, Guid id) => _things.Add(thing, id);

    /// <summary>Written beside the demo's uploads, so a demo that is opened again still knows who is who.</summary>
    public Task SaveAsync(IHostEnvironment files) =>
        File.WriteAllTextAsync(FileIn(files), JsonSerializer.Serialize(new Kept(_people, _things)));

    /// <summary>Null for a demo that was never told to its end.</summary>
    public static async Task<Cast?> FindAsync(IHostEnvironment files)
    {
        if (!File.Exists(FileIn(files)))
            return null;
        var kept = JsonSerializer.Deserialize<Kept>(await File.ReadAllTextAsync(FileIn(files)))!;
        var cast = new Cast();
        foreach (var (role, person) in kept.People)
            cast.Add(role, person);
        foreach (var (thing, id) in kept.Things)
            cast.Add(thing, id);
        return cast;
    }

    private static string FileIn(IHostEnvironment files) => Path.Combine(files.ContentRootPath, "cast.json");

    private sealed record Kept(IReadOnlyDictionary<string, Person> People, IReadOnlyDictionary<string, Guid> Things);
}
