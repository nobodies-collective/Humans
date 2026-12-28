using Humans.Base.Interfaces;
using Humans.Store.Services;

namespace Humans.Store.Data;

/// <summary>
/// Gives each store product and order without an event id the live event closest to its year: with one event, that one.
/// An order with no year (<c>0</c>) goes by the year it was created. Start-up runs it, before the years are dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "store.event-ids";

    // Ties fall to the earlier gate date, then the lower id, so every run picks the same event.
    private const string Targets = """
        WITH unfiled AS (
            SELECT 'Product' AS kind, p."Id" AS id, p."Year" AS year, p."Name" AS detail
            FROM store_products p
            WHERE p."EventSettingsId" IS NULL
            UNION ALL
            SELECT 'Order', s."Id", coalesce(nullif(s."Year", 0), extract(year FROM s."CreatedAt")::int),
                coalesce('Camp season ' || s."CampSeasonId", 'Team ' || s."TeamId")
            FROM store_orders s
            WHERE s."EventSettingsId" IS NULL),
        target AS (
            SELECT u.kind, u.id, u.year, u.detail, o."Id" AS event_id, o."EventName" AS event_name
            FROM unfiled u
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - u.year), e."GateOpeningDate", e."Id"
                LIMIT 1) o)
        """;

    internal static readonly Handover Handover = new(Key, "Store",
        "Give every store product and order the event of its year",
        "Nothing: start-up runs it on every other deployment",
        $"""
        {Targets}
        SELECT kind AS "Row", id AS "Id", year AS "Year", detail AS "Detail", event_name AS "Event"
        FROM target
        ORDER BY "Row" DESC, "Year", "Id"
        """,
        [
            $"""
            {Targets},
            products AS (
                UPDATE store_products p SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE t.kind = 'Product' AND p."Id" = t.id
                RETURNING p."Id", t.year, t.event_name),
            orders AS (
                UPDATE store_orders s SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE t.kind = 'Order' AND s."Id" = t.id
                RETURNING s."Id", t.year, t.event_name)
            SELECT '{StoreAuditActions.StoreEventIdStamped.Name}' AS action,
                '{StoreAuditSubjectTypes.Product}' AS subject_type, "Id" AS subject_id,
                'Filed ' || year || ' under ' || event_name AS description
            FROM products
            UNION ALL
            SELECT '{StoreAuditActions.StoreEventIdStamped.Name}', '{StoreAuditSubjectTypes.Order}', "Id",
                'Filed ' || year || ' under ' || event_name
            FROM orders
            """,
        ],
        [StoreAuditActions.StoreEventIdStamped],
        [
            new MigrationStep("Store", "20261211151321_DropStorePaymentMethod"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Store", "20261223122421_RequireStoreEventDropYear"),
        Retired = true,
    };
}
