using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Base.Extensions;
using Humans.Camps.Contracts;
using Humans.Holded.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Services.Dtos;
using Humans.Stripe.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Store.Services.Demo;

internal sealed class StoreDemoStory(
    Service orders, CatalogService catalog, ISettingsService settings, ICampService camps,
    IUserService users, IHoldedService holded, IStripeService stripe, IClock clock) : IDemoStory
{
    private const string ProductPrefix = "store:product:";
    private const string OrderPrefix = "store:order:";
    private const string LinePrefix = "store:line:";

    public DemoStoryKey Key => new("store");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, new("camps")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (holded.IsConfigured || stripe.IsStoreCheckoutConfigured)
        {
            world.Report("store: Holded or Store checkout is configured; no demo catalog or orders were created.");
            return;
        }
        var evt = settings.GetActiveEventSettings();
        if (evt is null)
        {
            world.Report("store: an active event is required.");
            return;
        }
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var madeCamps = await world.MadeAsync("camps:camp:", ct);
        var seasons = new List<(string Slug, Guid SeasonId, int Qty)>();
        foreach (var (slug, number, qty) in new[] { ("ember", 11, 2), ("moon", 12, 3) })
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(number), out var personId)
                || await users.GetUserInfoAsync(personId, ct) is not { IsFake: true } person || person.Id != personId
                || !madeCamps.TryGetValue($"camps:camp:{evt.Id:N}:{slug}", out var campId)
                || (await camps.GetCampByIdAsync(campId, ct))?.GetSeasonForEvent(evt.Id) is not { } season
                || !season.IsLead(personId))
            {
                world.Report("store: recorded demo barrios with unchanged fake leads are required.");
                return;
            }
            seasons.Add((slug, season.Id, qty));
        }
        var productId = await world.EnsureAsync($"{ProductPrefix}{evt.Id:N}",
            async (id, token) => await catalog.GetProductAsync(id, token) is not null,
            async (id, token) =>
            {
                var result = await catalog.CreateProductAsync(new ProductDto(id, evt.Year, "Demo shade cloth",
                    "An invented catalog item for local screen reviews.", 12.50m, 21m, 5m,
                    clock.TodayIn(evt.TimeZone).PlusDays(30), true)
                { EventSettingsId = evt.Id }, world.ActorUserId, id, token);
                if (!result.Succeeded) throw new InvalidOperationException($"Could not seed Store product: {result.ErrorMessage}");
                return id;
            }, ct);
        foreach (var (slug, seasonId, qty) in seasons)
        {
            var orderId = await world.EnsureAsync($"{OrderPrefix}{evt.Id:N}:{slug}",
                async (id, token) => await orders.GetOrderAsync(id, token) is not null,
                async (id, token) =>
                {
                    var result = await orders.CreateOrderAsync(seasonId, world.ActorUserId, id, token);
                    RequireSuccess(result);
                    return result.CreatedId!.Value;
                }, ct);
            await world.EnsureAsync($"{LinePrefix}{orderId:N}",
                async (id, token) => (await orders.GetOrderAsync(orderId, token))?.Lines.Any(l => l.Id == id) == true,
                async (id, token) =>
                {
                    RequireSuccess(await orders.AddLineAsync(orderId, productId, qty, world.ActorUserId, id, token));
                    return id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync("store:", ct))
        {
            try
            {
                AdminMutationResult? result = null;
                if (key.StartsWith(ProductPrefix, StringComparison.Ordinal))
                {
                    if (await catalog.GetProductAsync(id, ct) is { IsActive: true })
                        result = await catalog.DeactivateProductAsync(id, world.ActorUserId, ct);
                }
                else if (key.StartsWith(OrderPrefix, StringComparison.Ordinal))
                {
                    if (await orders.GetOrderAsync(id, ct) is { } order)
                    {
                        if (!order.IsDeletable)
                        {
                            await world.MarkLeftBehindAsync(key, "Normal order deletion requires zero balance, no invoice, payment or checkout.", ct);
                            continue;
                        }
                        result = await orders.DeleteOrderAsync(id, world.ActorUserId, ct);
                    }
                }
                else if (key.StartsWith(LinePrefix, StringComparison.Ordinal))
                {
                    var orderId = Guid.ParseExact(key.AsSpan(LinePrefix.Length, 32), "N");
                    if ((await orders.GetOrderAsync(orderId, ct))?.Lines.Any(l => l.Id == id) == true)
                    {
                        await world.MarkLeftBehindAsync(key, "Line retained with its order; reset does not alter amounts.", ct);
                        continue;
                    }
                }
                if (result is { Succeeded: false }) await world.MarkLeftBehindAsync(key, result.Refusal ?? "Refused", ct);
                else await world.MarkRetiredAsync(key, ct);
            }
            catch (AccessDeniedException)
            {
                await world.MarkLeftBehindAsync(key, "The initiating actor can no longer manage this record.", ct);
            }
        }
    }

    private static void RequireSuccess(MutationResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException($"Could not seed Store order: {result.ErrorKey}");
    }
}
