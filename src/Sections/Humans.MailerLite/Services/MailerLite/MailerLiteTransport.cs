using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using Humans.Base.Extensions;
using Humans.Base.Http;
using NodaTime;

namespace Humans.MailerLite.Services.MailerLite;

/// <summary>
/// Paces and retries MailerLite calls. One per call: the client is a singleton and must not hold an <see cref="HttpClient"/>.
/// </summary>
internal sealed class MailerLiteTransport(HttpClient http, IClock clock, ILogger logger) : ApiClientBase(http, baseUrl: null)
{
    private const int MaxSendAttempts = 3;

    // ML's rate-limit window is 60s; used when a 429 carries no Retry-After header.
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(60);

    // Ceiling on honoring Retry-After (60s window + skew headroom) — a malformed or
    // far-future header must not block callers for minutes; values above clamp to this.
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(90);

    protected override string ApiName => "MailerLite";

    // The admin pages say "timed out" for a TaskCanceledException and "unreachable" for the rest.
    protected override Exception Transient(string message, Exception? inner = null, HttpStatusCode? status = null) =>
        inner is TaskCanceledException ? new TaskCanceledException(message, inner) : base.Transient(message, inner, status);

    /// <summary>Returns the response whatever its status, after up to three attempts at a 429.</summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, HttpContent? content, CancellationToken ct,
        [CallerMemberName] string caller = "")
    {
        using var _ = logger.TimeOperation(operation: caller);
        for (var attempt = 1; ; attempt++)
        {
            using var req = new HttpRequestMessage(method, url);
            if (content is not null) req.Content = content;
            HttpResponseMessage resp;
            try
            {
                resp = await SendRawAsync(req, ct, caller);
            }
            catch (HttpRequestException ex)
            {
                logger.LogError(ex, "MailerLite HTTP call failed: {Method} {Url}", method, url);
                throw;
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "MailerLite HTTP call timed out: {Method} {Url}", method, url);
                throw;
            }
            if (resp.StatusCode != HttpStatusCode.TooManyRequests || attempt == MaxSendAttempts)
                return await SlowDownAsync(resp, method, url, ct);

            var retryAfter = resp.Headers.RetryAfter switch
            {
                { Delta: { } delta } => delta,
                { Date: { } date } => date - clock.GetCurrentInstant().ToDateTimeOffset(),
                _ => DefaultRetryAfter,
            };
            if (retryAfter < TimeSpan.Zero) retryAfter = TimeSpan.Zero;
            if (retryAfter > MaxRetryAfter) retryAfter = MaxRetryAfter;
            logger.LogWarning(
                "MailerLite returned 429; retrying in {Delay:0.#}s (attempt {Attempt}/{MaxAttempts}): {Method} {Url}",
                retryAfter.TotalSeconds, attempt, MaxSendAttempts, method, url);
            resp.Dispose();
            // Detach the caller-owned content so disposing this request doesn't dispose it.
            req.Content = null;
            await Task.Delay(retryAfter, ct);
        }
    }

    private async Task<HttpResponseMessage> SlowDownAsync(
        HttpResponseMessage resp, HttpMethod method, string url, CancellationToken ct)
    {
        if (resp.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
            && int.TryParse(values.FirstOrDefault(), CultureInfo.InvariantCulture, out var remaining))
        {
            // Reactive back-off — ML allows 120 req/min; drain proportionally to avoid 429s.
            var delay = remaining switch
            {
                < 5 => TimeSpan.FromSeconds(5),
                < 10 => TimeSpan.FromSeconds(2),
                < 20 => TimeSpan.FromSeconds(1),
                _ => TimeSpan.Zero,
            };
            if (delay > TimeSpan.Zero)
            {
                logger.LogWarning("MailerLite rate limit low ({Remaining} remaining); backing off {Delay:0.#}s before next call",
                    remaining, delay.TotalSeconds);
                try
                {
                    await Task.Delay(delay, ct);
                }
                catch (OperationCanceledException)
                {
                    // Dispose so we don't leak the socket — caller never sees this response.
                    resp.Dispose();
                    throw;
                }
            }
        }
        if (!resp.IsSuccessStatusCode)
            logger.LogWarning("MailerLite returned {StatusCode}: {Method} {Url}", (int)resp.StatusCode, method, url);
        return resp;
    }
}
