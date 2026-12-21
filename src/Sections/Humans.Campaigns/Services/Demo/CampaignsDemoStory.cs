using System.Globalization;
using Humans.Auth.Contracts;
using Humans.Base.Demo;
using Humans.Campaigns.Domain;

namespace Humans.Campaigns.Services.Demo;

internal sealed class CampaignsDemoStory(CampaignService campaigns, ISystemRoleService roles) : IDemoStory
{
    private const string KeyPrefix = "campaigns:campaign:";
    private const int CodeCount = 20;

    public DemoStoryKey Key => new("campaigns");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (!await roles.IsUserAdminAsync(world.ActorUserId, ct))
        {
            world.Report("campaigns: initiating actor no longer holds Admin; demo campaign was skipped.");
            return;
        }
        await world.EnsureAsync($"{KeyPrefix}distribution",
            async (id, token) => await campaigns.GetByIdAsync(id, token) is not null,
            async (id, token) =>
            {
                var created = await campaigns.CreateAsync("Demo code distribution",
                    "Invented campaign for reviewing detail and wave preparation. Codes are placeholders.",
                    "Demo code for {{Name}}", "Hello {{Name}}, your demo placeholder code is {{Code}}.",
                    null, world.ActorUserId, id, token);
                if (!created.Success)
                    throw new InvalidOperationException($"Could not create demo campaign: {created.ErrorKey}");
                var detail = (await campaigns.GetDetailPageAsync(id, token))!;
                if (detail.Stats.TotalCodes == 0)
                {
                    var codes = Enumerable.Range(1, CodeCount)
                        .Select(number => string.Create(CultureInfo.InvariantCulture, $"DEMO-ONLY-{id:N}-{number:D2}"));
                    var imported = await campaigns.ImportCodesCoreAsync(world.ActorUserId, id, codes, token);
                    if (!imported.Success)
                        throw new InvalidOperationException($"Could not import demo campaign codes: {imported.ErrorKey}");
                }
                if (detail.Campaign.Status == CampaignStatus.Draft)
                {
                    var activated = await campaigns.ActivateAsync(id, world.ActorUserId, token);
                    if (!activated.Success)
                        throw new InvalidOperationException($"Could not activate demo campaign: {activated.ErrorKey}");
                }
                return id;
            }, ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var admin = await roles.IsUserAdminAsync(world.ActorUserId, ct);
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            if (!admin)
            {
                await world.MarkLeftBehindAsync(key, "Initiating actor no longer holds Admin.", ct);
                continue;
            }
            var campaign = await campaigns.GetByIdAsync(id, ct);
            if (campaign is not null && campaign.Status != CampaignStatus.Completed)
            {
                var completed = await campaigns.CompleteAsync(id, world.ActorUserId, ct);
                if (!completed.Success)
                {
                    await world.MarkLeftBehindAsync(key, $"completion refused: {completed.ErrorKey}", ct);
                    continue;
                }
            }
            await world.MarkRetiredAsync(key, ct);
        }
    }
}
