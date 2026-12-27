using System.Net;
using System.Text;
using AwesomeAssertions;
using Humans.MailerLite.Services.MailerLite;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Humans.MailerLite.Tests.Services;

/// <summary>Which calls repeat, how the pace adapts, and how each failure reaches the admin pages.</summary>
public class MailerLiteTransportTests
{
    private const string NoSubscribers = """{"data":[],"meta":{"next_cursor":null}}""";
    private const string NoGroups = """{"data":[],"meta":{"current_page":1,"last_page":1}}""";
    private const string NewGroup = """{"data":{"id":"7","name":"Humans - New","created_at":"2026-01-01 00:00:00","active_count":0,"unsubscribed_count":0,"unconfirmed_count":0,"bounced_count":0,"junk_count":0}}""";

    private readonly CapturingLogger<MailerLiteClient> _logger = new();

    [HumansTheory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task ListGroups_FailedAnswer_ThrowsStatusWithoutRetry(HttpStatusCode status)
    {
        var mailerLite = new StubHandler((_, _) => Json(status, "{}"));

        var read = () => Client(mailerLite).ListGroupsAsync();

        (await read.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
        mailerLite.Requests.Should().ContainSingle();
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning
            && e.Message.Contains(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [HumansFact]
    public async Task CreateGroup_ConnectionFails_SaysWhyWithoutRetry()
    {
        var mailerLite = new StubHandler((_, _) => throw new HttpRequestException("No such host is known."));

        var create = () => Client(mailerLite).CreateGroupAsync("Humans - New");

        var failure = (await create.Should().ThrowAsync<HttpRequestException>()).Which;
        failure.StatusCode.Should().BeNull();
        failure.Message.Should().Contain("No such host is known.");
        mailerLite.Requests.Should().ContainSingle();
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Exception != null
            && e.Message.Contains("failed: POST /api/groups"));
    }

    [HumansFact]
    public async Task CreateGroup_RateLimited_ResendsSameBody()
    {
        var mailerLite = new StubHandler((_, attempt) =>
        {
            if (attempt > 1) return Json(HttpStatusCode.Created, NewGroup);
            var limited = Json(HttpStatusCode.TooManyRequests, "{}");
            limited.Headers.RetryAfter = new(TimeSpan.Zero);
            return limited;
        });

        (await Client(mailerLite).CreateGroupAsync("Humans - New")).Id.Should().Be("7");

        mailerLite.Requests.Should().Equal(
            ("POST /api/groups", """{"name":"Humans - New"}"""), ("POST /api/groups", """{"name":"Humans - New"}"""));
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.EndsWith("POST /api/groups"));
    }

    /// <summary>The admin pages catch exactly this type to say MailerLite was slow rather than unreachable.</summary>
    [HumansFact]
    public async Task ListGroups_MailerLiteTooSlow_ThrowsTaskCanceled()
    {
        var mailerLite = new StubHandler((_, _) => Json(HttpStatusCode.OK, NoSubscribers)) { Hangs = true };

        var read = () => Client(mailerLite, timeout: TimeSpan.FromMilliseconds(50)).ListGroupsAsync();

        await read.Should().ThrowAsync<TaskCanceledException>();
        mailerLite.Requests.Should().ContainSingle();
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Exception != null
            && e.Message.Contains("timed out: GET /api/"));
    }

    [HumansFact]
    public async Task ListGroups_CallerCancels_ThrowsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var mailerLite = new StubHandler((_, _) =>
        {
            caller.Cancel();
            throw new OperationCanceledException(caller.Token);
        });

        var read = () => Client(mailerLite).ListGroupsAsync(caller.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
        _logger.Entries.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(4, "5s")]
    [InlineData(9, "2s")]
    [InlineData(19, "1s")]
    public async Task ListGroups_FewCallsLeft_WaitsLonger(int remaining, string wait)
    {
        using var caller = new CancellationTokenSource();
        var mailerLite = new StubHandler((_, _) => Limited(NoSubscribers, remaining));

        // Cancelled as the wait is announced, so the test never sits through it.
        var read = () => Client(mailerLite, new CancelOnBackOff(_logger, caller)).ListGroupsAsync(caller.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
        _logger.Entries.Should().ContainSingle(e => e.Message.Contains($"backing off {wait}"));
    }

    [HumansFact]
    public async Task ListGroups_ManyCallsLeft_NeverWaits()
    {
        var mailerLite = new StubHandler((request, _) =>
            Limited(request.RequestUri!.AbsolutePath.EndsWith("/groups", StringComparison.Ordinal) ? NoGroups : NoSubscribers, 20));

        await Client(mailerLite).ListGroupsAsync();

        _logger.Entries.Should().BeEmpty();
    }

    private MailerLiteClient Client(StubHandler mailerLite, ILogger<MailerLiteClient>? logger = null, TimeSpan? timeout = null) =>
        new(new StubFactory(mailerLite, timeout ?? TimeSpan.FromSeconds(30)), NodaTime.SystemClock.Instance, logger ?? _logger);

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Limited(string body, int remaining)
    {
        var response = Json(HttpStatusCode.OK, body);
        response.Headers.Add("X-RateLimit-Remaining", remaining.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return response;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Route, string? Body)> Requests { get; } = [];
        public bool Hangs { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(($"{request.Method} {request.RequestUri!.AbsolutePath}",
                request.Content is null ? null : await request.Content.ReadAsStringAsync(ct)));
            if (Hangs) await Task.Delay(Timeout.Infinite, ct);
            return answer(request, Requests.Count);
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler, TimeSpan timeout) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.test/"), Timeout = timeout };
    }

    private sealed class CancelOnBackOff(CapturingLogger<MailerLiteClient> inner, CancellationTokenSource caller) : ILogger<MailerLiteClient>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            inner.Log(logLevel, eventId, state, exception, formatter);
            if (formatter(state, exception).Contains("backing off", StringComparison.Ordinal))
                caller.Cancel();
        }
    }
}
