using AwesomeAssertions;
using Humans.Store.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The store.event-ids handover against the real tables.</summary>
public class StoreEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesRowsTheirEvent()
    {
        await RevertDropAsync<StoreDbContext>("store.event-ids");
        var product = Guid.NewGuid();
        var stamped = Guid.NewGuid();
        var order = Guid.NewGuid();
        var yearZero = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO store_products ("Id", "Year", "EventSettingsId", "Name", "Description", "UnitPriceEur",
                "VatRatePercent", "OrderableUntil", "IsActive", "CreatedAt", "UpdatedAt") VALUES
                ('{product}', {NoEventYear}, NULL, 'Ice', '', 10, 21, '{Year}-12-31', true, now(), now()),
                ('{stamped}', {Year}, '{Later}', 'Tent', '', 10, 21, '{Year}-12-31', true, now(), now());
            INSERT INTO store_orders ("Id", "Year", "EventSettingsId", "TeamId", "State", "StateName", "CreatedAt", "UpdatedAt") VALUES
                ('{order}', {Year}, NULL, '{Guid.NewGuid()}', 0, 'Open', now(), now()),
                ('{yearZero}', 0, NULL, '{Guid.NewGuid()}', 0, 'Open', '{Year}-06-01T00:00:00Z', now());
            """);

        await RestartAsync();

        (await EventIdAsync("store_products", "Id", product)).Should().Be(Earliest.ToString());
        (await EventIdAsync("store_products", "Id", stamped)).Should().Be(Later.ToString());
        (await EventIdAsync("store_orders", "Id", order)).Should().Be(Earliest.ToString());
        (await EventIdAsync("store_orders", "Id", yearZero)).Should().Be(Earliest.ToString());
        (await AuditAsync("StoreEventIdStamped", product)).Should().Be($"Filed {NoEventYear} under Burn {Year} A");
        (await AuditAsync("StoreEventIdStamped", yearZero)).Should().Be($"Filed {Year} under Burn {Year} A");
        (await LeftoversAsync("store_products", "store_orders")).Should().BeNull();
    }
}
