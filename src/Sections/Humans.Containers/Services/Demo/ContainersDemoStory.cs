using Humans.Base.Demo;
using Humans.Containers.Contracts;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;

namespace Humans.Containers.Services.Demo;

internal sealed class ContainersDemoStory(Service containers, ISettingsService settings) : IDemoStory
{
    private const string KeyPrefix = "containers:";

    public DemoStoryKey Key => new("containers");
    public IReadOnlyList<DemoStoryKey> After => [new("camps"), TeamsDemo.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (settings.GetActiveEventSettings() is { } activeEvent)
        {
            var camps = await world.MadeAsync($"camps:camp:{activeEvent.Id:N}:", ct);
            foreach (var campId in camps.Values)
                await EnsureAsync(world, $"{KeyPrefix}camp:{campId:N}", campId, null, "Demo barrio equipment", ct);
        }
        else
        {
            world.Report("containers: no active event, so no demo barrio containers.");
        }

        var teams = await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct);
        if (teams.TryGetValue(TeamsDemo.Teams[0].Key, out var departmentId))
            await EnsureAsync(world, $"{KeyPrefix}department:{departmentId:N}", null, departmentId, "Demo Gate equipment", ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            if (await containers.GetByIdAsync(id, ct) is not null)
                await containers.DeleteAsync(id, world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private async Task EnsureAsync(
        IDemoWorld world, string key, Guid? campId, Guid? departmentId, string name, CancellationToken ct)
    {
        await world.EnsureAsync(key,
            async (id, token) => await containers.GetByIdAsync(id, token) is not null,
            async (id, token) =>
            {
                var data = new ContainerData(campId, name, "Invented inventory for reviewing container cards.")
                {
                    Inventory = new InventoryEdit(departmentId, $"DEMO{id.ToString("N")[..8]}"),
                };
                var result = await containers.CreateAsync(data, world.ActorUserId, id, token);
                if (result.Value is null)
                    throw new InvalidOperationException($"Could not create demo container: {result.ErrorKey}");
                return result.Value.Id;
            }, ct);
    }
}
