using Humans.Google.Services.Workspace;

namespace Humans.Google.Services;

/// <summary>Google API status codes that mark a grant as permanently failed rather than retryable.</summary>
internal static class DrivePermissionErrorPolicy
{
    /// <summary>400 = invalid address, 403 = ineligible domain or recipient, 404 = not found.</summary>
    public static bool IsPermanentFailure(GoogleClientError? error) =>
        error is { IsTransient: false, StatusCode: 400 or 403 or 404 };
}
