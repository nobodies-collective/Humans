using Humans.Base.Demo;
using Humans.Preapprovals.Contracts;

namespace Humans.Preapprovals.Services.Demo;

/// <summary>
/// Takes back a pre-approval that an expense claim already holds, so the claim asks its owner for a correction. A story
/// of its own because Expenses' story files that claim, and needs the grants first.
/// </summary>
internal sealed class HeldPreapprovalDemoStory(PreapprovalSeeding seeding) : IDemoStory
{
    private const string GrantKey = PreapprovalsDemoStory.GrantKeyPrefix + PreapprovalsDemoStory.RevokedWhileHeld;

    public DemoStoryKey Key => new("preapprovals-held");

    public IReadOnlyList<DemoStoryKey> After => [PreapprovalsDemoStory.StoryKey, new("expenses")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if ((await world.MadeAsync(GrantKey, ct)).TryGetValue(GrantKey, out var grantId)
            && await seeding.GetGrantAsync(grantId, ct) is { Status: GrantStatus.Claimed })
            await seeding.EndGrantAsync(grantId, world.ActorUserId, ct);
    }

    /// <summary>The grant is retired with the others.</summary>
    public Task RetireAsync(IDemoWorld world, CancellationToken ct) => Task.CompletedTask;
}
