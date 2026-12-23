using Humans.Google.Contracts;

namespace Humans.Google.Services.Workspace;

internal sealed class StubGoogleDriveActivityClient
    : IGoogleDriveActivityClient
{
    public bool IsConfigured => false;

    public Task<string> GetServiceAccountEmailAsync(CancellationToken ct = default)
        => Task.FromResult("stub-service-account@example.iam.gserviceaccount.com");

    public Task<string?> GetServiceAccountClientIdAsync(CancellationToken ct = default)
        => Task.FromResult<string?>(null);

    public IAsyncEnumerable<DriveActivityEvent> QueryActivityAsync(
        string googleItemId,
        string sinceIsoTimestamp,
        CancellationToken ct = default) =>
        AsyncEnumerable.Empty<DriveActivityEvent>();

    public Task<string?> TryResolvePersonEmailAsync(string peopleId, CancellationToken ct = default)
    {
        // Pass through email-shaped inputs (the real connector does the same).
        return Task.FromResult(
            peopleId.StartsWith("people/", StringComparison.Ordinal) ? null : peopleId);
    }
}
