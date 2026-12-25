using Humans.Base.Demo;

namespace Humans.Testing;

/// <summary>The demo ledger in memory, with <see cref="DemoCast.Size"/> cast members already made.</summary>
public sealed class FakeDemoWorld : IDemoWorld
{
    private readonly Dictionary<string, Guid> _made = Enumerable.Range(1, DemoCast.Size)
        .ToDictionary(DemoCast.HumanKey, _ => Guid.NewGuid(), StringComparer.Ordinal);

    public int Generation => 1;

    public Guid ActorUserId { get; } = Guid.NewGuid();

    public List<string> Lines { get; } = [];

    /// <summary>Keys whose row was created, in order; a run that changes nothing adds none.</summary>
    public List<string> Created { get; } = [];

    public Dictionary<string, string?> Ended { get; } = new(StringComparer.Ordinal);

    public Guid Human(int n) => _made[DemoCast.HumanKey(n)];

    public void Add(string key, Guid id) => _made[key] = id;

    public async Task<Guid> EnsureAsync(
        string key, Func<Guid, CancellationToken, Task<bool>> exists, Func<Guid, CancellationToken, Task<Guid>> create,
        CancellationToken ct)
    {
        if (_made.TryGetValue(key, out var id) && (Ended.ContainsKey(key) || await exists(id, ct))) return id;
        Created.Add(key);
        return _made[key] = await create(Guid.NewGuid(), ct);
    }

    public Task<IReadOnlyDictionary<string, Guid>> MadeAsync(string keyPrefix, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, Guid>>(_made
            .Where(e => e.Key.StartsWith(keyPrefix, StringComparison.Ordinal) && !Ended.ContainsKey(e.Key))
            .ToDictionary(StringComparer.Ordinal));

    public Task MarkRetiredAsync(string key, CancellationToken ct)
    {
        Ended[key] = null;
        return Task.CompletedTask;
    }

    public Task MarkLeftBehindAsync(string key, string reason, CancellationToken ct)
    {
        Ended[key] = reason;
        return Task.CompletedTask;
    }

    public void Report(string line) => Lines.Add(line);
}
