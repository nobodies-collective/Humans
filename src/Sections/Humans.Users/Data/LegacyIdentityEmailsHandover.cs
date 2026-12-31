using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Users.Contracts;
using Humans.Users.Helpers;

namespace Humans.Users.Data;

/// <summary>
/// Gives an account whose only address sits in the old <c>users."Email"</c> column a confirmed address of its own.
/// </summary>
/// <remarks>
/// Accounts that already have a confirmed address are left alone: the column outlives an address its owner removed.
/// An address another account confirmed, or one on the erased list, is never given out.
/// </remarks>
internal static class LegacyIdentityEmailsHandover
{
    internal const string Key = "users.legacy-identity-emails";

    /// <summary><c>EmailNormalization.NormalizeForComparison</c> in SQL.</summary>
    private static string Comparable(string column) =>
        $"""regexp_replace(lower(btrim({column})), '@googlemail\.com$', '@gmail.com')""";

    // The fingerprint is ErasedAddressFingerprint.Compute in SQL. Of two accounts with the same address, the older gets it.
    private static readonly string Pending = $"""
        WITH legacy AS (
            SELECT u."Id" AS user_id, u."CreatedAt" AS created_at, btrim(u."Email") AS email,
                {Comparable("u.\"Email\"")} AS comparable
            FROM users u
            WHERE u."State" NOT IN ('Deleted', 'Merged') AND btrim(u."Email") ~ '^[^@]+@[^@]+$'
                AND NOT EXISTS (SELECT 1 FROM user_emails e WHERE e."UserId" = u."Id" AND e."IsVerified")),
        pending AS (
            SELECT DISTINCT ON (l.comparable) l.user_id, l.email, l.comparable
            FROM legacy l
            WHERE NOT EXISTS (SELECT 1 FROM user_emails e
                    WHERE e."IsVerified" AND {Comparable("e.\"Email\"")} = l.comparable)
                AND NOT EXISTS (SELECT 1 FROM erased_addresses x
                    WHERE x."Fingerprint" = sha256(convert_to('{ErasedAddressFingerprint.Prefix}' || CASE
                        WHEN l.comparable LIKE '%@gmail.com'
                            THEN replace(split_part(split_part(l.comparable, '@', 1), '+', 1), '.', '') || '@gmail.com'
                        ELSE l.comparable END, 'UTF8')))
            ORDER BY l.comparable, l.created_at, l.user_id)
        """;

    internal static readonly Handover Handover = new(Key, "Users",
        "Give each account whose only address is in the old users.Email column a confirmed address of its own",
        "users.Email, NormalizedEmail and EmailConfirmed, in their drop PR",
        $"""
        {Pending}
        SELECT user_id AS "User", email AS "Old address" FROM pending ORDER BY user_id
        """,
        [
            $"""
            {Pending},
            existing AS (
                SELECT DISTINCT ON (p.user_id) p.user_id, e."Id" AS email_id
                FROM pending p
                JOIN user_emails e ON e."UserId" = p.user_id AND {Comparable("e.\"Email\"")} = p.comparable
                ORDER BY p.user_id, e."Id"),
            confirmed AS (
                UPDATE user_emails e SET "IsVerified" = true, "IsNotificationTarget" = true, "UpdatedAt" = now()
                FROM existing x
                WHERE e."Id" = x.email_id),
            added AS (
                INSERT INTO user_emails ("Id", "UserId", "Email", "IsVerified", "IsNotificationTarget", "Visibility",
                    "CreatedAt", "UpdatedAt")
                SELECT gen_random_uuid(), p.user_id, p.email, true, true, '{nameof(ContactFieldVisibility.BoardOnly)}',
                    now(), now()
                FROM pending p
                WHERE NOT EXISTS (SELECT 1 FROM existing x WHERE x.user_id = p.user_id))
            SELECT '{UsersAuditActions.LegacyIdentityEmailBackfilled.Name}' AS action,
                '{AuditSubjectTypes.User}' AS subject_type, user_id AS subject_id,
                'Backfilled verified UserEmail row from legacy User.Email column: ' || email AS description
            FROM pending
            """,
        ],
        [UsersAuditActions.LegacyIdentityEmailBackfilled],
        [new MigrationStep("Users", "20261227121213_DropUsersGoogleEmail")])
    {
        // Until it has run, an erased or merged account can still look like a live one here.
        AfterHandover = TombstoneStateHandover.Key,
        Before = new MigrationStep("Users", "20261231032306_DropUsersLegacyEmailColumns"),
        Retired = true,
    };
}
