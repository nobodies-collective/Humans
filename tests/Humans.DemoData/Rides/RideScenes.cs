using System.Globalization;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Rideshare.Domain;
using Humans.Rideshare.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Rides;

/// <summary>Who drives, who needs a lift, and who found each other.</summary>
internal static class RideScenes
{
    private const int FirstDayThere = -1;
    private const int FirstDayBack = 5;

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-103, "Rideshare opens", OpenAsync),
        .. RidePlans.Lifts.Select(lift => new Scene(lift.Posted, "Drivers offer seats", world => OfferAsync(world, lift)) { Time = new LocalTime(18, 0) }),
        .. RidePlans.Requests.Select(lifter => new Scene(lifter.Posted, "People look for a lift", world => RequestAsync(world, lifter)) { Time = new LocalTime(18, 30) }),
        .. RidePlans.Asks.Select(ask => new Scene(ask.Day, "People ask for a seat", world => AskAsync(world, ask)) { Time = new LocalTime(21, 0) }),
        .. RidePlans.Asks.Where(ask => ask.Ends is not InterestStatus.Pending)
            .Select(ask => new Scene(ask.Day + 2, "Seats are given away", world => EndAsync(world, ask)) { Time = new LocalTime(8, 30) }),

        new(-76, "A car breaks down", async world => Done(await AsDriverAsync(world, RidePlans.Broken, async (rides, there, back) =>
        {
            Done(await rides.CancelOfferAsync(there), RidePlans.Broken);
            return await rides.CancelOfferAsync(back);
        }), RidePlans.Broken)),
        new(-81, "A driver only goes one way", async world => Done(await AsDriverAsync(world, RidePlans.OneWay, (rides, _, back) => rides.CancelOfferAsync(back)), RidePlans.OneWay)),
        new(-79, "Somebody finds another way", async world =>
        {
            var gone = RidePlans.Requests.Single(r => r.Key is RidePlans.Gone);
            Done(await world.AsAsync(world.Cast[gone.Who], services =>
                services.GetRequiredService<IRideshareService>().CancelRequestAsync(world.Cast.Id(gone.Key))), gone.Key);
        }),
        new(-77, "Drivers change their plans", async world =>
        {
            var late = RidePlans.Lifts.Single(l => l.Key is RidePlans.LeavesLate);
            Done(await AsDriverAsync(world, late.Key, (rides, _, back) =>
                rides.UpdateOfferAsync(back, SaveOf(world, late, RideshareDirection.Outbound, FirstDayBack + 2))), late.Key);
        }),
    ];

    private static async Task OpenAsync(World world)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.CantinaAdmin]);
        await browser.SubmitAsync("/Rideshare/Admin", "form[action='/Rideshare/Admin']",
            ("DestinationLabel", "Elsewhere, near Castejón de Monegros"),
            ("DestinationLatitude", "41.69993"), ("DestinationLongitude", "-0.13722"),
            ("InboundWindowStart", Day(world, FirstDayThere)), ("InboundWindowEnd", Day(world, 3)),
            ("OutboundWindowStart", Day(world, FirstDayBack)), ("OutboundWindowEnd", Day(world, 8)));
    }

    private static Task OfferAsync(World world, Lift lift) => world.AsAsync(world.Cast[lift.Driver], async services =>
    {
        var rides = services.GetRequiredService<IRideshareService>();
        Done(await rides.CreateOfferAsync(world.Cast.Id(EventScenes.ThisYear), SaveOf(world, lift, RideshareDirection.Inbound, lift.Leaves)), lift.Key);
        var trip = (await SeeAsync(world, rides)).Trips.Single(t => t.UserId == world.Cast[lift.Driver].Id && t.Direction is RideshareDirection.Inbound);
        world.Cast.Add(lift.Key, trip.Id);
        world.Cast.Add(WayBack(lift.Key), trip.LinkedTripId!.Value);
    });

    private static Task RequestAsync(World world, Lifter lifter) => world.AsAsync(world.Cast[lifter.Who], async services =>
    {
        var rides = services.GetRequiredService<IRideshareService>();
        Done(await rides.CreateRequestAsync(world.Cast.Id(EventScenes.ThisYear), new RequestSave(
            lifter.IsWayHome ? RideshareDirection.Outbound : RideshareDirection.Inbound, lifter.From, PickupLatitude: null, PickupLongitude: null,
            world.Gate.PlusDays(lifter.Day), lifter.People, lifter.Luggage, lifter.PaysFuel, lifter.Notes)), lifter.Key);
        world.Cast.Add(lifter.Key, (await SeeAsync(world, rides)).Requests.Single(r => r.UserId == world.Cast[lifter.Who].Id).Id);
    });

    private static async Task AskAsync(World world, Ask ask)
    {
        var trip = world.Cast.Id(ask.IsWayHome ? WayBack(ask.Lift) : ask.Lift);
        Guid? request = ask.Request is null ? null : world.Cast.Id(ask.Request);
        await world.AsAsync(world.Cast[ask.Request is null ? ask.Who : DriverOf(ask)], async services =>
            Done(await services.GetRequiredService<IRideshareService>().ExpressInterestAsync(trip, request, ask.Seats, ask.Message), ask.Lift));
    }

    /// <summary>Whoever was asked answers; whoever asked takes it back.</summary>
    private static async Task EndAsync(World world, Ask ask)
    {
        var (asker, asked) = ask.Request is null ? (ask.Who, DriverOf(ask)) : (DriverOf(ask), ask.Who);
        await world.AsAsync(world.Cast[ask.Ends is InterestStatus.Withdrawn ? asker : asked], async services =>
        {
            var rides = services.GetRequiredService<IRideshareService>();
            var trip = world.Cast.Id(ask.IsWayHome ? WayBack(ask.Lift) : ask.Lift);
            var id = (await SeeAsync(world, rides)).Interests.Single(i => i.TripId == trip && i.FromUserId == world.Cast[asker].Id
                && i.RequestId == (ask.Request is null ? null : world.Cast.Id(ask.Request))).Id;
            Done(ask.Ends switch
            {
                InterestStatus.Accepted => await rides.AcceptInterestAsync(id),
                InterestStatus.Declined => await rides.DeclineInterestAsync(id),
                _ => await rides.WithdrawInterestAsync(id),
            }, ask.Lift);
        });
    }

    private static Task<RideshareMutationResult> AsDriverAsync(
        World world, string lift, Func<IRideshareService, Guid, Guid, Task<RideshareMutationResult>> act) =>
        world.AsAsync(world.Cast[RidePlans.Lifts.Single(l => string.Equals(l.Key, lift, StringComparison.Ordinal)).Driver],
            services => act(services.GetRequiredService<IRideshareService>(), world.Cast.Id(lift), world.Cast.Id(WayBack(lift))));

    private static Task<RideshareSnapshot> SeeAsync(World world, IRideshareService rides) => rides.GetSnapshotAsync(world.Cast.Id(EventScenes.ThisYear));

    private static TripSave SaveOf(World world, Lift lift, RideshareDirection direction, int day) => new(
        direction, lift.From, MemberLatitude: null, MemberLongitude: null,
        direction is RideshareDirection.Inbound ? lift.Via : [.. lift.Via.Reverse()],
        world.Gate.PlusDays(day), lift.Days, lift.Overnight, lift.Vehicle, lift.Seats, lift.Room, lift.RoomNote, lift.HouseRules, lift.Detours, lift.Cost, lift.CostNote);

    private static string DriverOf(Ask ask) => RidePlans.Lifts.Single(l => string.Equals(l.Key, ask.Lift, StringComparison.Ordinal)).Driver;

    private static string WayBack(string lift) => $"{lift}:back";

    private static string Day(World world, int day) => LocalDatePattern.Iso.Format(world.Gate.PlusDays(day));

    private static void Done(RideshareMutationResult result, string what) => World.Require(
        result is { Refusal: null, AccessFailure: null }, string.Create(CultureInfo.InvariantCulture, $"{what} was refused: {result.Refusal?.Key}{result.AccessFailure}"));
}
