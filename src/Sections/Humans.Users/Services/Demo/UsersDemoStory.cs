using System.Globalization;
using Humans.Base.Demo;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Users.Services.Demo;

internal sealed class UsersDemoStory(
    IAccountProvisioningService provisioning,
    IUserEmailService emails,
    IProfileEditorService profiles,
    IUserManagement users,
    HumanLifecycleService lifecycle,
    AccountDeletionService deletion,
    LegalNameService legalNames,
    IClock clock) : IDemoStory
{
    private const string KeyPrefix = "users:state:";

    public DemoStoryKey Key => new("users");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var state in new[] { "suspended", "deletion", "name-change", "name-fix" })
            await world.EnsureAsync($"{KeyPrefix}{state}",
                async (id, token) => (await users.GetRawUserInfoAsync(id, token)) is { IsTombstone: false },
                (id, token) => CreateAsync(id, state, world, token), ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, userId) in await world.MadeAsync(KeyPrefix, ct))
        {
            var result = await deletion.PurgeAsync(userId, world.ActorUserId, ct);
            if (result.Success)
                await world.MarkRetiredAsync(key, ct);
            else
                await world.MarkLeftBehindAsync(key, $"purge refused: {result.ErrorKey}", ct);
        }
    }

    private async Task<Guid> CreateAsync(Guid id, string state, IDemoWorld world, CancellationToken ct)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"Demo {state} {world.Generation}");
        var user = await users.GetRawUserInfoAsync(id, ct);
        if (user is null)
        {
            var errors = await provisioning.CreateAccountAsync(id, name, clock.GetCurrentInstant());
            if (errors.Count > 0)
                throw new InvalidOperationException($"Could not create {name}: {string.Join(", ", errors)}");
        }

        var email = await emails.AddVerifiedEmailAsync(id, $"demo-{id:N}@localhost", ct);
        if (email.ErrorKey is not null)
            throw new InvalidOperationException($"Could not add {name}'s email: {email.ErrorKey}");

        var profile = await profiles.SaveProfileAsync(id, new ProfileSaveRequest(
            name, "Demo", state, null, null, null, null, null,
            "Invented account for reviewing account status screens.", null, null, null,
            null, null, null, null, null, true, null, null, false), ct);
        if (!profile.Succeeded)
            throw new InvalidOperationException($"Could not save {name}'s profile: {profile.ErrorKey}");

        await users.MarkFakeAsync(id, world.ActorUserId, "Demo account state", ct);
        if (string.Equals(state, "suspended", StringComparison.Ordinal) && user?.IsSuspended != true)
        {
            var result = await lifecycle.SuspendAsync(id, "Demo account suspension", world.ActorUserId, ct);
            if (!result.Success)
                throw new InvalidOperationException($"Could not suspend {name}: {result.ErrorKey}");
        }
        else if (string.Equals(state, "deletion", StringComparison.Ordinal) && user?.IsDeletionPending != true)
        {
            var result = await deletion.RequestDeletionAsync(id, world.ActorUserId, ct);
            if (!result.Success)
                throw new InvalidOperationException($"Could not request {name}'s deletion: {result.ErrorKey}");
        }
        else if (string.Equals(state, "name-change", StringComparison.Ordinal))
            await legalNames.SaveRequestAsync(id, "Demo", "Renamed", ct);
        else if (string.Equals(state, "name-fix", StringComparison.Ordinal))
            await legalNames.AskForFixAsync(id, world.ActorUserId, ct);
        return id;
    }
}
