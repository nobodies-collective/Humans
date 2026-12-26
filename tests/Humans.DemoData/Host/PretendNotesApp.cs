using System.Net;
using System.Net.Http.Json;

namespace Humans.DemoData.Host;

/// <summary>An app people can sign in to with their Humans account. It says who it is at its own web address, as most apps do.</summary>
internal sealed class PretendNotesApp : HttpMessageHandler
{
    public const string ClientId = "https://notes.example.org/oauth/client.json";
    public const string ReturnAddress = "https://notes.example.org/oauth/callback";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(string.Equals(request.RequestUri?.AbsoluteUri, ClientId, StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { client_id = ClientId, client_name = "Notes", redirect_uris = new[] { ReturnAddress }, token_endpoint_auth_method = "none" }),
            }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
}
