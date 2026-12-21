using Humans.Base.Demo;
using Humans.Rideshare.Domain;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;

namespace Humans.Rideshare.Services.Demo;

internal sealed class RideshareDemoStory(CachingRideshareService rides, ISettingsService events, IUserService users) : IDemoStory
{
    private const string TripPrefix = "rideshare:trip:";
    private const string RequestPrefix = "rideshare:request:";
    private const string InterestPrefix = "rideshare:interest:";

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
        var returnId = await world.EnsureAsync($"{TripPrefix}{evt.Id:N}:return",
            async (id, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Trips.Any(t => t.Id == id),
            async (_, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Trips.Single(t => t.Id == offerId).LinkedTripId
                ?? throw new InvalidOperationException("The demo offer has no inverse leg."), ct);

        var requestIds = new Dictionary<RideshareDirection, Guid>();
        foreach (var (direction, rider, date, place, latitude, longitude) in new[]
                 {
                     (RideshareDirection.Inbound, inboundRider, settings.InboundWindowStart, "Madrid", 40.4168, -3.7038),
                     (RideshareDirection.Outbound, outboundRider, settings.OutboundWindowStart, "Barcelona", 41.3874, 2.1686),
                 })
        {
            requestIds[direction] = await world.EnsureAsync($"{RequestPrefix}{evt.Id:N}:{direction}",
                async (id, token) => (await rides.GetSnapshotAsync(evt.Id, token)).Requests.Any(r => r.Id == id),
                async (id, token) =>
                {
                    RequireSuccess(await rides.CreateRequestAsync(evt.Id, new RequestSave(direction, place, latitude,
                        longitude, date, 1, LuggageSize.Moderate, true, null), rider, id, token));
                    return id;
                }, ct);
        }
        await TellInterestsAsync(world, evt.Id, offerId, returnId, requestIds[RideshareDirection.Outbound], crowd, ct);
    }

    private async Task TellInterestsAsync(
        IDemoWorld world, Guid eventId, Guid offerId, Guid returnId, Guid requestId,
        IReadOnlyDictionary<string, Guid> crowd, CancellationToken ct)
    {
        if (!crowd.TryGetValue(DemoCast.HumanKey(14), out var pendingRider)
            || !crowd.TryGetValue(DemoCast.HumanKey(16), out var declinedRider)
            || !crowd.TryGetValue(DemoCast.HumanKey(17), out var withdrawnRider))
        {
            world.Report("rideshare: the additional active cast volunteers for interests are not available.");
            return;
        }
        (string Key, Guid TripId, Guid? RequestId, Guid Actor, InterestStatus Status)[] interests =
        [
            ("pending", offerId, null, pendingRider, InterestStatus.Pending),
            ("accepted", offerId, null, crowd[DemoCast.HumanKey(12)], InterestStatus.Accepted),
            ("declined", offerId, null, declinedRider, InterestStatus.Declined),
            ("withdrawn", returnId, null, withdrawnRider, InterestStatus.Withdrawn),
            ("answer", returnId, requestId, crowd[DemoCast.HumanKey(11)], InterestStatus.Pending),
        ];
        var snapshot = await rides.GetSnapshotAsync(eventId, ct);
        var participants = interests.Select(i => i.Actor).Concat(interests.Select(i => i.RequestId is { } id
            ? snapshot.Requests.Single(r => r.Id == id).UserId : snapshot.Trips.Single(t => t.Id == i.TripId).UserId)).Distinct();
        foreach (var participant in participants)
        {
            var person = await users.GetUserInfoAsync(participant, ct);
            if (person is { IsFake: true } && person.Id == participant) continue;
            world.Report("rideshare: interest notifications require unchanged fake cast actors and posting owners.");
            return;
        }
        foreach (var interest in interests)
        {
            await world.EnsureAsync($"{InterestPrefix}{eventId:N}:{interest.Key}",
                async (id, token) => (await rides.GetSnapshotAsync(eventId, token)).Interests.Any(i => i.Id == id),
                async (id, token) =>
                {
                    RequireSuccess(await rides.ExpressInterestAsync(interest.TripId, interest.RequestId,
                        interest.RequestId is null ? 1 : 0, interest.Actor, id, token));
                    var current = (await rides.GetSnapshotAsync(eventId, token)).Interests.Single(i => i.Id == id);
                    if (current.Status == InterestStatus.Pending)
                    {
                        var owner = interest.RequestId is { } rid
                            ? snapshot.Requests.Single(r => r.Id == rid).UserId
                            : snapshot.Trips.Single(t => t.Id == interest.TripId).UserId;
                        var result = interest.Status switch
                        {
                            InterestStatus.Accepted => await rides.AcceptInterestAsync(id, owner, token),
                            InterestStatus.Declined => await rides.DeclineInterestAsync(id, owner, token),
                            InterestStatus.Withdrawn => await rides.WithdrawInterestAsync(id, interest.Actor, token),
                            _ => new RideshareMutationResult(),
                        };
                        RequireSuccess(result);
                    }
                    return id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in (await world.MadeAsync("rideshare:", ct))
            .OrderBy(pair => pair.Key.StartsWith(InterestPrefix, StringComparison.Ordinal) ? 0 : 1))
        {
            var isTrip = key.StartsWith(TripPrefix, StringComparison.Ordinal);
            var isInterest = key.StartsWith(InterestPrefix, StringComparison.Ordinal);
            var prefix = isTrip ? TripPrefix : isInterest ? InterestPrefix : RequestPrefix;
            var eventId = Guid.ParseExact(key.AsSpan(prefix.Length, 32), "N");
            var snapshot = await rides.GetSnapshotAsync(eventId, ct);
            RideshareMutationResult? result = null;
            if (isInterest && snapshot.Interests.FirstOrDefault(i => i.Id == id) is { Status: InterestStatus.Pending or InterestStatus.Accepted } interest)
                result = await rides.WithdrawInterestAsync(id, interest.FromUserId, ct);
            else if (isTrip && snapshot.Trips.FirstOrDefault(t => t.Id == id) is { } trip)
                result = await rides.CancelOfferAsync(id, trip.UserId, ct);
            else if (!isTrip && !isInterest && snapshot.Requests.FirstOrDefault(r => r.Id == id) is { } request)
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
