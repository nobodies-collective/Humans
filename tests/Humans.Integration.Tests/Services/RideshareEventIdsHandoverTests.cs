using AwesomeAssertions;
using Humans.Rideshare.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The rideshare.event-ids handover against the real tables.</summary>
public class RideshareEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesRidesTheirEvent()
    {
        await RevertDropAsync<RideshareDbContext>("rideshare.event-ids");
        var trip = Guid.NewGuid();
        var request = Guid.NewGuid();
        var settings = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO rideshare_trips ("Id", "UserId", "Year", "EventSettingsId", "Direction", "MemberPlaceLabel",
                "MemberLatitude", "MemberLongitude", "DepartureDate", "ExpectedDurationDays", "VehicleType", "SeatsOffered",
                "LuggageCapacity", "WillingToDetour", "CostSharing", "Status", "CreatedAt", "UpdatedAt")
            VALUES ('{trip}', '{Guid.NewGuid()}', {Year}, NULL, 'Inbound', 'Paris', 48.8, 2.3, '{Year}-07-01', 1, 'Car', 3,
                'Moderate', false, 'ShareFuel', 'Active', now(), now());
            INSERT INTO rideshare_requests ("Id", "UserId", "Year", "EventSettingsId", "Direction", "PickupPlaceLabel",
                "PickupLatitude", "PickupLongitude", "DesiredDate", "PartySize", "LuggageLoad", "CanContributeToFuel",
                "Status", "CreatedAt", "UpdatedAt")
            VALUES ('{request}', '{Guid.NewGuid()}', {NoEventYear}, NULL, 'Inbound', 'Lyon', 45.7, 4.8, '{Year}-07-01', 1,
                'Minimal', true, 'Active', now(), now());
            INSERT INTO rideshare_settings ("Id", "Year", "EventSettingsId", "DestinationLabel", "DestinationLatitude",
                "DestinationLongitude", "InboundWindowStart", "InboundWindowEnd", "OutboundWindowStart", "OutboundWindowEnd", "UpdatedAt")
            VALUES ('{settings}', {Year}, NULL, 'Elsewhere', 43.2, -2.4, '{Year}-07-01', '{Year}-07-10', '{Year}-07-12',
                '{Year}-07-20', now());
            """);

        await RestartAsync();

        (await EventIdAsync("rideshare_trips", "Id", trip)).Should().Be(Earliest.ToString());
        (await EventIdAsync("rideshare_requests", "Id", request)).Should().Be(Earliest.ToString());
        (await EventIdAsync("rideshare_settings", "Id", settings)).Should().Be(Earliest.ToString());
        (await AuditAsync("RideshareEventStamped", request)).Should().Be($"Filed {NoEventYear} under Burn {Year} A");
        (await LeftoversAsync("rideshare_trips", "rideshare_requests", "rideshare_settings")).Should().BeNull();
    }
}
