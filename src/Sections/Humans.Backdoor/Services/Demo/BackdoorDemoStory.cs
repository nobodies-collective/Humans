using Humans.Base.Demo;
using NodaTime;

namespace Humans.Backdoor.Services.Demo;

internal sealed class BackdoorDemoStory(BackdoorApiKeyService keys, IClock clock) : IDemoStory
{
    private const string KeyPrefix = "backdoor:key:";
    private static readonly Duration SampleLifetime = Duration.FromHours(12);

    public DemoStoryKey Key => new("backdoor");
    public IReadOnlyList<DemoStoryKey> After => [];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (!await keys.IsEligibleAsync(world.ActorUserId, ct))
        {
            world.Report("backdoor: initiating actor is not eligible to own keys; key fixtures were skipped.");
            return;
        }
        foreach (var state in new[] { "active", "expired", "revoked" })
        {
            await world.EnsureAsync($"{KeyPrefix}{state}",
                (id, token) => keys.ContainsAsync(id, token),
                async (id, token) =>
                {
                    var now = clock.GetCurrentInstant();
                    await keys.CreateForDemoAsync(id, world.ActorUserId, $"Demo {state} key",
                        string.Equals(state, "active", StringComparison.Ordinal) ? now + SampleLifetime : now, token);
                    if (string.Equals(state, "revoked", StringComparison.Ordinal))
                        RequireRevoked(await keys.RevokeAsync(id, world.ActorUserId, token));
                    return id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            var error = await keys.RevokeAsync(id, world.ActorUserId, ct);
            if (error is null or BackdoorKeyError.AlreadyRevoked or BackdoorKeyError.NotFound)
                await world.MarkRetiredAsync(key, ct);
            else
                await world.MarkLeftBehindAsync(key, $"Revocation refused: {error}", ct);
        }
    }

    private static void RequireRevoked(BackdoorKeyError? error)
    {
        if (error is not (null or BackdoorKeyError.AlreadyRevoked))
            throw new InvalidOperationException($"Could not revoke demo key: {error}");
    }
}
