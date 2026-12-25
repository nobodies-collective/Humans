using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Humans.Backdoor.OAuth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using BackdoorSection = Humans.Backdoor.Section;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>An AI app that a person connects with "Sign in with Humans": the browser that approves it and the calls it makes.</summary>
internal sealed class BackdoorApp : IDisposable
{
    private static readonly BackdoorOAuthClient App = BackdoorOAuthClients.ClaudeTypedId;

    private readonly HttpClient _browser;

    /// <summary>The app's own calls: no cookies, so only a token says who is calling.</summary>
    private readonly HttpClient _app;

    private BackdoorApp(HttpClient browser, HttpClient app)
    {
        _browser = browser;
        _app = app;
    }

    public static async Task<BackdoorApp> OpenAsync(HumansWebApplicationFactory factory, string persona)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var options = new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        };
        var browser = factory.CreateClient(options);
        await factory.SignInAsFullyOnboardedAsync(browser, persona);
        options.HandleCookies = false;
        return new BackdoorApp(browser, factory.CreateClient(options));
    }

    /// <summary>The whole way in: the person allows the app, and the app collects its tokens.</summary>
    public async Task<BackdoorTokens> ConnectAsync()
    {
        var verifier = NewVerifier();
        using var response = await ExchangeAsync(await ApproveAsync(verifier), verifier);
        return await ReadTokensAsync(response);
    }

    /// <summary>The person presses Allow. Returns the code the app gets back.</summary>
    public async Task<string> ApproveAsync(string verifier)
    {
        var query = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["client_id"] = App.ClientId,
            ["redirect_uri"] = App.RedirectUris[0],
            ["response_type"] = "code",
            ["code_challenge"] = System.Buffers.Text.Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
            ["scope"] = "claudeai",
            ["state"] = "test",
            ["resource"] = new Uri(_browser.BaseAddress!, BackdoorSection.McpPath).ToString(),
        };
        using var allowed = await _browser.PostFormAsync(
            QueryHelpers.AddQueryString("/" + BackdoorSection.AuthorizePath, query), "/" + BackdoorSection.AuthorizePath,
            [.. query.Select(p => (p.Key, p.Value!)), ("decision", "allow")]);
        return QueryHelpers.ParseQuery(allowed.Headers.Location!.Query)["code"].ToString();
    }

    public Task<HttpResponseMessage> ExchangeAsync(string code, string verifier) => PostTokenAsync(
        new("grant_type", "authorization_code"), new("code", code), new("code_verifier", verifier),
        new("redirect_uri", App.RedirectUris[0]));

    public Task<HttpResponseMessage> RefreshAsync(string refreshToken) => PostTokenAsync(
        new("grant_type", "refresh_token"), new("refresh_token", refreshToken));

    public async Task<HttpStatusCode> CallAsync(string accessToken)
    {
        using var response = await FindToolsAsync(accessToken);
        return response.StatusCode;
    }

    /// <summary>Asks the MCP endpoint which tools the holder of this token may use.</summary>
    public async Task<HttpResponseMessage> FindToolsAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BackdoorSection.McpPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        request.Content = new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"find_tools","arguments":{}}}""",
            Encoding.UTF8, "application/json");
        return await _app.SendAsync(request);
    }

    /// <summary>A button press in the person's own browser.</summary>
    public Task<HttpResponseMessage> PostFormAsync(string pageUrl, string postUrl) => _browser.PostFormAsync(pageUrl, postUrl);

    public static string NewVerifier() => System.Buffers.Text.Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static async Task<BackdoorTokens> ReadTokensAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new(body.GetProperty("access_token").GetString()!, body.GetProperty("refresh_token").GetString()!);
    }

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private async Task<HttpResponseMessage> PostTokenAsync(params KeyValuePair<string, string>[] fields)
    {
        using var form = new FormUrlEncodedContent(fields.Append(new("client_id", App.ClientId)));
        return await _app.PostAsync("/" + BackdoorSection.TokenPath, form);
    }
}

internal sealed record BackdoorTokens(string Access, string Refresh);
