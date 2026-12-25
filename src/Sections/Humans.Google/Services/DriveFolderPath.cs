using Humans.Google.Services.Workspace;

namespace Humans.Google.Services;

/// <summary>
/// Shared by the resource path refresh and the access sync, so an unregistered folder (a Workgroup's) is named the
/// same way in emails and the sync log.
/// </summary>
internal static class DriveFolderPath
{
    public const string Separator = " / ";

    /// <summary>
    /// Null when any read fails or the walk never reaches a root, so a suffix is never shown as the path. A Shared
    /// Drive root reads as an anonymous "Drive" folder: its name comes only from <c>drives.get</c>, never a guess.
    /// </summary>
    public static async Task<string?> ResolveAsync(
        IGoogleDrivePermissionsClient drivePermissions, string fileId, ILogger logger, CancellationToken ct,
        DriveFileMetadata? initialFile = null)
    {
        var segments = new List<string>();
        var currentId = fileId;
        string? knownDriveId = null;
        const int maxDepth = 20;

        for (var depth = 0; depth < maxDepth; depth++)
        {
            if (string.Equals(currentId, knownDriveId, StringComparison.Ordinal))
                return BuildDrivePath(await drivePermissions.GetSharedDriveAsync(currentId, ct), currentId, segments, logger);

            var result = depth == 0 && initialFile is not null
                ? new DriveFileMetadataResult(initialFile, null)
                : await drivePermissions.GetFileAsync(currentId, ct);
            if (result.File is not { } file)
            {
                if (result.Error?.StatusCode == 404)
                    logger.LogWarning("Drive folder {GoogleId} not found", currentId);
                return null;
            }

            // A root may not report its own DriveId. Keep the last one found while walking up.
            if (file.DriveId is { Length: > 0 } driveId)
                knownDriveId = driveId;
            if (string.Equals(currentId, knownDriveId, StringComparison.Ordinal))
                return BuildDrivePath(await drivePermissions.GetSharedDriveAsync(currentId, ct), currentId, segments, logger);

            if (file.Parents is not { Count: > 0 } parents)
            {
                if (knownDriveId is null)
                {
                    // Only drives.get distinguishes an unlabeled drive root from an orphan.
                    // A 403 may be a rate limit; only 400/404 confirm the orphan case.
                    var drive = await drivePermissions.GetSharedDriveAsync(currentId, ct);
                    if (drive.Drive is not null)
                        return BuildDrivePath(drive, currentId, segments, logger);
                    if (drive.Error is { StatusCode: not (400 or 404) })
                        return null;
                }

                return BuildPath(segments, file.Name);
            }

            if (file.Name is null)
                return null;

            segments.Add(file.Name);
            currentId = parents[0];
        }

        // A bounded walk must not overwrite a known full path with a suffix.
        return null;
    }

    private static string? BuildDrivePath(
        SharedDriveMetadataResult result, string driveId, List<string> segments, ILogger logger)
    {
        if (result.Drive?.Name is { Length: > 0 } driveName)
            return BuildPath(segments, driveName);

        logger.LogWarning(
            "Shared Drive {DriveId} name unavailable (HTTP {StatusCode}); not resolving the path",
            driveId, result.Error?.StatusCode);
        return null;
    }

    private static string? BuildPath(List<string> segments, string? rootName)
    {
        if (rootName is null)
            return null;

        segments.Add(rootName);
        segments.Reverse();
        return string.Join(Separator, segments);
    }
}
