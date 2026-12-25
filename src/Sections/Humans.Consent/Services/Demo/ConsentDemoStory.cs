using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Teams.Contracts;

namespace Humans.Consent.Services.Demo;

internal sealed class ConsentDemoStory(IAdminLegalDocumentService documents, HoldListService holdList) : IDemoStory
{
    private const string DocumentKey = "consent:document:optional";
    private const string HoldNameKey = "consent:hold-name";

    /// <summary>The invented legal name of demo human 10, who stays in the review queue.</summary>
    private const string HeldName = "Marco Bernard";

    public DemoStoryKey Key => new("consent");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, TeamsDemo.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var teams = await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct);
        if (!teams.TryGetValue(TeamsDemo.TeamKeyPrefix + "consent", out var teamId))
        {
            world.Report("consent: the recorded demo Consent team is required.");
            return;
        }
        await world.EnsureAsync(DocumentKey,
            async (id, token) => await documents.GetLegalDocumentWithVersionsAsync(id, token) is not null,
            async (id, token) =>
            {
                if (await documents.GetLegalDocumentWithVersionsAsync(id, token) is not null) return id;
                var result = await ((LegalDocumentSyncService)documents).CreateLegalDocumentWithInitialSyncAsync(
                    new AdminLegalDocumentUpsertRequest("Demo optional document", teamId, false, false, 7, null),
                    world.ActorUserId, id, token);
                return result?.Document.Id ?? throw new InvalidOperationException("Could not create the demo legal-document row.");
            }, ct);
        world.Report("consent: an inactive optional document, with no content or GitHub source; required consent is unchanged.");

        await world.EnsureAsync(HoldNameKey, holdList.ExistsAsync,
            async (id, token) =>
            {
                if (!await holdList.ExistsAsync(id, token))
                    await holdList.AddAsync(id, HeldName, "Demo entry", world.ActorUserId, token);
                return id;
            }, ct);
        world.Report("consent: one hold-list name, matching a demo human in the review queue.");
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync(DocumentKey, ct))
        {
            try
            {
                if (await documents.GetLegalDocumentWithVersionsAsync(id, ct) is { IsActive: true })
                    await ((LegalDocumentSyncService)documents).ArchiveLegalDocumentAsync(id, world.ActorUserId, ct);
                await world.MarkRetiredAsync(key, ct);
            }
            catch (AccessDeniedException)
            {
                await world.MarkLeftBehindAsync(key, "The initiating actor can no longer archive this document.", ct);
            }
        }

        foreach (var (key, id) in await world.MadeAsync(HoldNameKey, ct))
        {
            try
            {
                await holdList.RemoveAsync(id, world.ActorUserId, ct);
                await world.MarkRetiredAsync(key, ct);
            }
            catch (AccessDeniedException)
            {
                await world.MarkLeftBehindAsync(key, "The initiating actor can no longer change the hold list.", ct);
            }
        }
    }
}
