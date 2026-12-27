using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Humans.Base.Configuration;
using Humans.Google.Services.Workspace;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Humans.Google.Tests.Infrastructure;

/// <summary>What a translation call sends and how it fails. The access token comes from a stand-in on this machine.</summary>
public sealed class GoogleTranslationTransportTests : IDisposable
{
    private const string Endpoint = "https://translation.googleapis.com/language/translate/v2";

    private readonly HttpListener _tokens = new();
    private readonly CapturingLogger<GoogleTranslationClient> _logger = new();
    private readonly string _tokenUri;

    public GoogleTranslationTransportTests()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        _tokenUri = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/token/";
        probe.Stop();
        _tokens.Prefixes.Add(_tokenUri);
        _tokens.Start();
        _ = AnswerTokensAsync();
    }

    public void Dispose() => _tokens.Close();

    [HumansFact]
    public async Task Translate_LongList_SendsAuthorizedBatches()
    {
        var google = new StubHandler(request => Translated(request.Texts));

        var result = await Client(google).TranslateAsync([.. Enumerable.Range(1, 101).Select(i => $"t{i}")], "en", "es");

        result.Should().HaveCount(101).And.EndWith("t101!");
        google.Requests.Select(r => r.Texts.Count).Should().Equal(100, 1);
        google.Requests.Should().OnlyContain(r => r.Url == Endpoint && r.Authorization == "Bearer stand-in-token");
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Translate_FailedAnswer_NamesLanguageWithoutRetry(HttpStatusCode status)
    {
        var google = new StubHandler(_ => new HttpResponseMessage(status) { Content = new StringContent("API disabled") });

        var translate = () => Client(google).TranslateAsync(["Hello"], "en", "es");

        await translate.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"Translation to 'es' failed (HTTP {(int)status}).*");
        google.Requests.Should().ContainSingle();
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("API disabled"))
            .Which.Message.Should().NotContain("stand-in-token");
    }

    [HumansFact]
    public async Task Translate_ConnectionFails_ThrowsHttpFailure()
    {
        var google = new StubHandler(_ => throw new HttpRequestException("No such host is known."));

        var translate = () => Client(google).TranslateAsync(["Hello"], "en", "es");

        await translate.Should().ThrowAsync<HttpRequestException>().WithMessage("*No such host is known.*");
    }

    [HumansFact]
    public async Task Translate_CallerCancels_ThrowsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var google = new StubHandler(_ =>
        {
            caller.Cancel();
            throw new OperationCanceledException(caller.Token);
        });

        var translate = () => Client(google).TranslateAsync(["Hello"], "en", "es", caller.Token);

        await translate.Should().ThrowAsync<OperationCanceledException>();
    }

    private GoogleTranslationClient Client(StubHandler google)
    {
        using var key = RSA.Create(2048);
        return new GoogleTranslationClient(new HttpClient(google), Options.Create(new GoogleWorkspaceSettings
        {
            ServiceAccountKeyJson = JsonSerializer.Serialize(new
            {
                type = "service_account",
                project_id = "humans-test",
                private_key_id = "1",
                private_key = key.ExportPkcs8PrivateKeyPem(),
                client_email = "test@humans-test.iam.gserviceaccount.com",
                client_id = "1",
                token_uri = _tokenUri,
            }),
        }), _logger);
    }

    private async Task AnswerTokensAsync()
    {
        while (_tokens.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _tokens.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(
                """{"access_token":"stand-in-token","expires_in":3600,"token_type":"Bearer"}"""u8.ToArray());
            context.Response.Close();
        }
    }

    private static HttpResponseMessage Translated(IReadOnlyList<string> texts) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            JsonSerializer.Serialize(new { data = new { translations = texts.Select(t => new { translatedText = t + "!" }) } }),
            Encoding.UTF8, "application/json"),
    };

    private sealed record Call(string Url, string? Authorization, IReadOnlyList<string> Texts);

    private sealed class StubHandler(Func<Call, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<Call> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var call = new Call(request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(),
                [.. body.RootElement.GetProperty("q").EnumerateArray().Select(q => q.GetString()!)]);
            Requests.Add(call);
            return answer(call);
        }
    }
}
