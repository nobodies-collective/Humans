using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Rideshare.Domain;
using Humans.Rideshare.Services;
using Humans.Rideshare.ViewComponents;
using Humans.Settings.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;

namespace Humans.Rideshare.Tests.Contributions;

/// <summary><c>/Search</c> shows what the board shows, and no more.</summary>
public sealed class SearchContributorTests
{
    private static readonly LocalDate July3 = new(2027, 7, 3);
    private static readonly RideshareSettingsData Destination = new("Elsewhere", 43.2, -2.4, July3, July3, July3, July3);

    private readonly EventSettingsInfo _event = new(Guid.NewGuid(), "Elsewhere 2027", 2027, "Europe/Madrid", July3,
        -14, 6, 9, new Dictionary<int, int>(), null, null);

    [HumansFact]
    public async Task Search_BoardEntries_AreFoundByPlace()
    {
        var ride = Ride("Barcelona");
        var request = Request("Barcelona Sants");

        (await SearchAsync("barcelona", Destination, [ride, Ride("Paris")], [request]))
            .Should().Equal(new SearchHit(ride.Id, "Barcelona", 100), new SearchHit(request.Id, "Barcelona Sants", 80));
    }

    [HumansFact]
    public async Task Search_FullOrCancelled_IsNotFound()
    {
        var full = Ride("Barcelona") with { SeatsAccepted = 3 };
        var cancelledRide = Ride("Barcelona") with { Status = TripStatus.Cancelled };
        var cancelledRequest = Request("Barcelona") with { Status = RequestStatus.Cancelled };

        (await SearchAsync("barcelona", Destination, [full, cancelledRide], [cancelledRequest])).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Search_BoardNotSetUp_FindsNothing() =>
        (await SearchAsync("barcelona", settings: null, [], [Request("Barcelona")])).Should().BeEmpty();

    private async Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query, RideshareSettingsData? settings, IReadOnlyList<TripView> rides, IReadOnlyList<RequestView> requests)
    {
        var events = Substitute.For<ISettingsService>();
        events.GetActiveEventSettings().Returns(_event);
        var rideshare = Substitute.For<IRideshareService>();
        rideshare.GetSnapshotAsync(_event.Id, Arg.Any<CancellationToken>())
            .Returns(new RideshareSnapshot(_event.Id, _event.EventName, settings, rides, requests, []));
        var services = new ServiceCollection().AddSingleton(events).AddSingleton(rideshare).BuildServiceProvider();

        var category = ((ISearchContributor)new Section()).Categories().Should().ContainSingle().Subject;
        category.ResultComponent.Should().Be<RideshareSearchResultViewComponent>();
        return await category.SearchAsync(services, query, CancellationToken.None);
    }

    private static TripView Ride(string place) => new(
        Guid.NewGuid(), Guid.NewGuid(), RideshareDirection.Inbound, place, 41.4, 2.2, [], null, July3, 1, null,
        VehicleType.Car, SeatsOffered: 3, SeatsAccepted: 0, LuggageSize.Minimal, null, null, false,
        CostSharing.ShareFuel, null, null, TripStatus.Active, default);

    private static RequestView Request(string place) => new(
        Guid.NewGuid(), Guid.NewGuid(), RideshareDirection.Inbound, place, 41.4, 2.2, July3, 1,
        LuggageSize.Minimal, true, null, RequestStatus.Active, false, default);
}
