using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Humans.Base.Http;
using Humans.Didit.Contracts;
using Microsoft.Extensions.Options;
using NodaTime.Text;

namespace Humans.Didit.Services;

/// <summary>
/// Didit's v3 sessions API. Response bodies carry the person's birth date and document name, so they are read once
/// into <see cref="DiditDecision"/> and never logged; the document name itself is never read.
/// </summary>
internal sealed class DiditClient(HttpClient http, IOptions<DiditOptions> options)
    : ApiClientBase(http, options.Value.BaseUrl), IDiditService
{
    /// <summary>Didit's warning when the document's name scores below the console's name-match threshold.</summary>
    internal const string NameMismatchRisk = "FULL_NAME_MISMATCH_WITH_PROVIDED";

    protected override string ApiName => "Didit";

    protected override void Authorize(HttpRequestMessage request)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
            throw new InvalidOperationException("Didit:ApiKey is not set.");
        if (string.IsNullOrWhiteSpace(options.Value.WorkflowId))
            throw new InvalidOperationException("Didit:WorkflowId is not set.");
        request.Headers.Add("x-api-key", options.Value.ApiKey);
    }

    public async Task<DiditSession> StartAsync(DiditSessionRequest request, CancellationToken ct = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "v3/session/");
        message.Content = JsonContent.Create(new
        {
            workflow_id = options.Value.WorkflowId,
            vendor_data = request.UserId.ToString(),
            callback = request.ReturnUrl.AbsoluteUri,
            language = request.Language,
            expected_details = new { first_name = request.ExpectedFirstName, last_name = request.ExpectedLastName },
        });
        using var response = await SendAsync(message, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        return new DiditSession(root.GetProperty("session_id").GetString()!, new Uri(root.GetProperty("url").GetString()!));
    }

    public async Task<DiditDecision?> GetDecisionAsync(string sessionId, CancellationToken ct = default)
    {
        // The id arrives from the browser: only a GUID reaches the URL path.
        if (!Guid.TryParse(sessionId, out var id)) return null;
        using var message = new HttpRequestMessage(HttpMethod.Get, $"v3/session/{id:D}/decision/");
        using var response = await SendRawAsync(message, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(response, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return Parse(json.RootElement, id.ToString("D"));
    }

    internal static DiditDecision Parse(JsonElement root, string sessionId)
    {
        var status = StatusOf(Text(root, "status"));
        var userId = Guid.TryParse(Text(root, "vendor_data"), out var vendor) ? vendor : (Guid?)null;
        var documents = root.TryGetProperty("id_verifications", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().ToList()
            : [];
        var parsed = LocalDatePattern.Iso.Parse(documents.Count > 0 ? Text(documents[0], "date_of_birth") ?? "" : "");
        var birthDate = parsed.Success ? parsed.Value : (NodaTime.LocalDate?)null;
        var nameMismatch = documents.Any(d =>
            d.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array &&
            warnings.EnumerateArray().Any(w => string.Equals(Text(w, "risk"), NameMismatchRisk, StringComparison.Ordinal)));
        return new DiditDecision(sessionId, userId, status, birthDate, nameMismatch);
    }

    /// <summary>Didit's docs show both "Approved" and "APPROVED".</summary>
    private static DiditStatus StatusOf(string? status) => status?.ToUpperInvariant() switch
    {
        "APPROVED" => DiditStatus.Approved,
        "DECLINED" or "ABANDONED" or "EXPIRED" or "KYC EXPIRED" => DiditStatus.Declined,
        _ => DiditStatus.Pending,
    };

    private static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
