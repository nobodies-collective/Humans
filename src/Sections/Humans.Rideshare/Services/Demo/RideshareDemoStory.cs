using Humans.Base.Demo;
using Humans.Rideshare.Domain;
using Humans.Settings.Contracts;

namespace Humans.Rideshare.Services.Demo;

internal sealed class RideshareDemoStory(CachingRideshareService rides, ISettingsService events) : IDemoStory
{
    private const string TripPrefix = "rideshare:trip:";
    private const string RequestPrefix = "rideshare:request:";

    public DemoStoryKey Key => new("rideshare");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var evt = events.GetActiveEventSettings();
        if (evt is null || (await rides.GetSnapshotAsync(evt.Id, ct)).Settings is not { } settings)
        {
            world.Report("rideshare: configure the active event's destination and travel windows before topping up.");
            return;
        }
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        if (!crowd.TryGetValue(DemoCast.HumanKey(11), out var driver)
            || !crowd.TryGetValue(DemoCast.HumanKey(12), out var inboundRider)
            || !crowd.TryGetValue(DemoCast.HumanKey(13), out var outboundRider))
        {
            world.Report("rideshare: the three active cast volunteers are not available.");
            return;
        }

        var offerId = await world.EnsureAsync($"{TripPrefix}{evt.Id:N}:offer",
            async (id, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Trips.Any(t => t.Id == id),
            async (id, token) =>
            {
                RequireSuccess(await rides.CreateOfferAsync(evt.Id, new TripSave(RideshareDirection.Inbound,
                    "Barcelona", 41.3874, 2.1686, [], settings.InboundWindowStart, 1, null,
                    VehicleType.Van, 3, LuggageSize.Lots, null, null, true, CostSharing.ShareFuel, null), driver, id, token));
                return id;
            }, ct);
        await world.EnsureAsync($"{TripPrefix}{evt.Id:N}:return",
            async (id, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Trips.Any(t => t.Id == id),
            async (_, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Trips.Single(t => t.Id == offerId).LinkedTripId
                ?? throw new InvalidOperationException("The demo offer has no inverse leg."), ct);

        foreach (var (direction, rider, date, place, latitude, longitude) in new[]
                 {
                     (RideshareDirection.Inbound, inboundRider, settings.InboundWindowStart, "Madrid", 40.4168, -3.7038),
                     (RideshareDirection.Outbound, outboundRider, settings.OutboundWindowStart, "Barcelona", 41.3874, 2.1686),
                 })
        {
            await world.EnsureAsync($"{RequestPrefix}{evt.Id:N}:{direction}",
                async (id, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Requests.Any(r => r.Id == id),
                async (id, token) =>
                {
                    RequireSuccess(await rides.CreateRequestAsync(evt.Id, new RequestSave(direction, place, latitude,
                        longitude, date, 1, LuggageSize.Moderate, true, null), rider, id, token));
                    return id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync("rideshare:", ct))
        {
            var isTrip = key.StartsWith(TripPrefix, StringComparison.Ordinal);
            var prefix = isTrip ? TripPrefix : RequestPrefix;
            var eventId = Guid.ParseExact(key.AsSpan(prefix.Length, 32), "N");
            var snapshot = await rides.GetSnapshotAsync(eventId, ct);
            RideshareMutationResult? result = null;
            if (isTrip && snapshot.Trips.FirstOrDefault(t => t.Id == id) is { } trip)
                result = await rides.CancelOfferAsync(id, trip.UserId, ct);
            else if (!isTrip && snapshot.Requests.FirstOrDefault(r => r.Id == id) is { } request)
                result = await rides.CancelRequestAsync(id, request.UserId, ct);

            if (result is { Refusal: not null } or { AccessFailure: not null })
                await world.MarkLeftBehindAsync(key, $"Cancellation refused: {result.Refusal?.Key ?? result.AccessFailure.ToString()}", ct);
            else
                await world.MarkRetiredAsync(key, ct);
        }
    }

    private static void RequireSuccess(RideshareMutationResult result)
    {
        if (result.Refusal is not null || result.AccessFailure is not null)
            throw new InvalidOperationException($"Could not seed rideshare: {result.Refusal?.Key ?? result.AccessFailure.ToString()}");
    }
}
