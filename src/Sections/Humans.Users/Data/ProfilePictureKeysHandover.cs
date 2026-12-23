using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Users.Services;

namespace Humans.Users.Data;

/// <summary>
/// Stores the file key of each profile picture that has none. Those files are named by the profile's own id, which is
/// about to be dropped; with the key stored, the file stays where it is and is found without that id.
/// </summary>
internal static class ProfilePictureKeysHandover
{
    internal const string Key = "users.profile-pictures-by-user-id";

    private const string Pending = $"""
        WITH pending AS (
            SELECT "UserId" AS user_id, '{ProfilePictureKeys.Prefix}' || "Id"::text || CASE "ProfilePictureContentType"
                WHEN 'image/jpeg' THEN '.jpg'
                WHEN 'image/png' THEN '.png'
                WHEN 'image/webp' THEN '.webp'
                ELSE '' END AS file_key
            FROM user_profiles
            WHERE "ProfilePictureContentType" IS NOT NULL AND "ProfilePictureStorageKey" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Users",
        "Store the file key of each profile picture whose file is still found by the profile's id",
        "The profile id, in its drop PR",
        $"""
        {Pending}
        SELECT user_id AS "User", file_key AS "File" FROM pending ORDER BY user_id
        """,
        [
            $"""
            {Pending},
            stored AS (
                UPDATE user_profiles p SET "ProfilePictureStorageKey" = n.file_key
                FROM pending n
                WHERE p."UserId" = n.user_id
                RETURNING p."UserId", n.file_key)
            SELECT '{UsersAuditActions.ProfilePictureRekeyed.Name}' AS action, '{AuditSubjectTypes.User}' AS subject_type,
                "UserId" AS subject_id, 'Profile picture file recorded as ' || file_key AS description
            FROM stored
            """,
        ],
        [UsersAuditActions.ProfilePictureRekeyed],
        [new MigrationStep("Users", "20261206153347_DropUserProfilePictureUrl")])
    {
        Retired = true,
    };
}
