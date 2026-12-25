namespace Humans.DemoData.Telling;

/// <summary>Who and what the story has made so far, by the name the story gave it.</summary>
internal sealed class Cast
{
    private readonly Dictionary<string, Person> _people = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _things = new(StringComparer.Ordinal);

    public IReadOnlyCollection<Person> People => _people.Values;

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
}
