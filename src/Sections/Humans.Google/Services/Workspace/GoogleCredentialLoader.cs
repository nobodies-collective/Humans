using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Humans.Base.Configuration;

namespace Humans.Google.Services.Workspace;

/// <summary>Authenticates as the service account itself: no domain-wide delegation.</summary>
internal static class GoogleCredentialLoader
{
    /// <summary><see cref="GoogleWorkspaceSettings.ServiceAccountKeyJson"/> wins over the key path; throws when neither is set.</summary>
    public static async Task<GoogleCredential> LoadScopedAsync(
        GoogleWorkspaceSettings settings,
        CancellationToken ct,
        params string[] scopes)
    {
        await using Stream stream = !string.IsNullOrEmpty(settings.ServiceAccountKeyJson)
            ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(settings.ServiceAccountKeyJson))
            : !string.IsNullOrEmpty(settings.ServiceAccountKeyPath)
                ? File.OpenRead(settings.ServiceAccountKeyPath)
                : throw new InvalidOperationException(
                    "Google Workspace credentials not configured. " +
                    "Set GoogleWorkspace:ServiceAccountKeyPath or GoogleWorkspace:ServiceAccountKeyJson.");

        var credential = (await CredentialFactory
            .FromStreamAsync<ServiceAccountCredential>(stream, ct)
            .ConfigureAwait(false))
            .ToGoogleCredential();
        return credential.CreateScoped(scopes);
    }

    internal static async Task<string> GetServiceAccountEmailAsync(
        GoogleWorkspaceSettings settings, CancellationToken ct)
    {
        const string unknownEmail = "unknown@serviceaccount.iam.gserviceaccount.com";
        var json = await GetServiceAccountJsonAsync(settings, ct);
        if (json is null)
            return unknownEmail;

        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("client_email", out var email)
            ? email.GetString() ?? unknownEmail
            : unknownEmail;
    }

    internal static async Task<string?> GetServiceAccountJsonAsync(
        GoogleWorkspaceSettings settings, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(settings.ServiceAccountKeyJson))
        {
            return settings.ServiceAccountKeyJson;
        }

        if (!string.IsNullOrEmpty(settings.ServiceAccountKeyPath))
        {
            return await File.ReadAllTextAsync(settings.ServiceAccountKeyPath, ct);
        }

        return null;
    }
}
