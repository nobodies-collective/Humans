using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using NodaTime;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>
/// Stripe at its HTTP edge, behind the real SDK: Checkout Sessions, payments, refunds and disputes that remember what
/// happened to them. A request it does not know fails the test instead of reaching the network.
/// </summary>
internal sealed class FakeStripe(IClock clock) : HttpMessageHandler
{
    public const string WebhookSecret = "whsec_test_fake_stripe";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, FakeSession> _sessions = new(StringComparer.Ordinal);
    private readonly List<FakeRefund> _refunds = [];
    private readonly Dictionary<string, string> _idempotent = new(StringComparer.Ordinal);
    private readonly List<string> _requests = [];
    private int _ids;
    private (string Request, int Left, TaskCompletionSource All)? _meeting;

    /// <summary>What goes wrong with a request such as <c>POST /v1/refunds</c>; null lets it through.</summary>
    public Func<string, StripeFault?>? Fault { get; set; }

    /// <summary>Method and path of every request, in order.</summary>
    public IReadOnlyList<string> Requests
    {
        get { lock (_gate) return [.. _requests]; }
    }

    public IReadOnlyList<FakeSession> Sessions
    {
        get { lock (_gate) return [.. _sessions.Values.OrderBy(s => s.Number)]; }
    }

    public IReadOnlyList<FakeRefund> Refunds
    {
        get { lock (_gate) return [.. _refunds]; }
    }

    /// <summary>Holds the next <paramref name="count"/> requests that start with <paramref name="request"/> until all are in, so their callers race.</summary>
    public void AnswerTogether(string request, int count)
    {
        lock (_gate) _meeting = (request, count, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
    }

    public FakeSession SessionFor(Guid orderId) => Sessions.Single(s => string.Equals(s.OrderId, orderId.ToString(), StringComparison.Ordinal));

    /// <summary>The buyer pays on Stripe's page.</summary>
    public FakeSession Pay(Guid orderId)
    {
        var session = SessionFor(orderId);
        lock (_gate)
        {
            if (!string.Equals(session.Status, "open", StringComparison.Ordinal))
                throw new InvalidOperationException($"Session {session.Id} is {session.Status}; nobody can pay it.");
            session.Status = "complete";
            session.PaymentStatus = "paid";
            session.IntentStatus = "succeeded";
            session.PaidAt = clock.GetCurrentInstant();
        }
        return session;
    }

    /// <summary>The buyer's bank takes the money back.</summary>
    public void Dispute(Guid orderId, string status = "needs_response") => SessionFor(orderId).DisputeStatus = status;

    /// <summary>Somebody refunds in Stripe's own dashboard: no Humans metadata.</summary>
    public void RefundInDashboard(Guid orderId, long amountMinor)
    {
        var session = SessionFor(orderId);
        lock (_gate)
            _refunds.Add(new FakeRefund(NextId("re"), session.IntentId, amountMinor, "succeeded", new Dictionary<string, string>(StringComparer.Ordinal)));
    }

    /// <summary>The body and <c>Stripe-Signature</c> header Stripe sends about a session.</summary>
    public (string Body, string Signature) SessionEvent(string type, FakeSession session)
    {
        string body;
        lock (_gate)
            body = new JsonObject
            {
                ["id"] = NextId("evt"),
                ["object"] = "event",
                ["type"] = type,
                ["data"] = new JsonObject { ["object"] = ToJson(session, expandCharge: false) },
            }.ToJsonString();
        return (body, Sign(body));
    }

    /// <summary>Real time, not the test's clock: the SDK checks a signature's age against the machine's.</summary>
    public static string Sign(string body, string secret = WebhookSecret)
    {
        var at = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{at}.{body}"));
        return $"t={at},v1={Convert.ToHexStringLower(hash)}";
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var query = Fields(request.RequestUri.Query);
        var form = request.Content is null
            ? []
            : Fields(await request.Content.ReadAsStringAsync(cancellationToken));
        var key = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;

        await MeetAsync($"{request.Method} {path}", cancellationToken);
        var fault = Fault?.Invoke($"{request.Method} {path}");
        if (fault == StripeFault.TimesOut)
            throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.");
        if (fault == StripeFault.ServerError)
            return Answer(HttpStatusCode.InternalServerError, Error("api_error", "Stripe is down."));

        HttpStatusCode status;
        string answer;
        lock (_gate)
        {
            _requests.Add($"{request.Method} {path}");
            if (key is not null && _idempotent.TryGetValue(key, out var earlier))
            {
                (status, answer) = (HttpStatusCode.OK, earlier);
            }
            else
            {
                (status, answer) = Handle(request.Method, path, query, form);
                if (key is not null && status == HttpStatusCode.OK)
                    _idempotent[key] = answer;
            }
        }
        // Stripe did it, and the answer never arrived.
        if (fault == StripeFault.LosesAnswer)
            throw new HttpRequestException("The response ended prematurely.");
        return Answer(status, answer);
    }

    private async Task MeetAsync(string request, CancellationToken cancellationToken)
    {
        TaskCompletionSource all;
        lock (_gate)
        {
            if (_meeting is not { } meeting || !request.StartsWith(meeting.Request, StringComparison.Ordinal))
                return;
            all = meeting.All;
            _meeting = meeting.Left > 1 ? meeting with { Left = meeting.Left - 1 } : null;
            if (_meeting is null)
                all.SetResult();
        }
        await all.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }

    private (HttpStatusCode Status, string Body) Handle(
        HttpMethod method, string path, Dictionary<string, string> query, Dictionary<string, string> form)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return (method.Method, parts) switch
        {
            ("POST", ["v1", "checkout", "sessions"]) => Ok(ToJson(CreateSession(form), expandCharge: false)),
            ("GET", ["v1", "checkout", "sessions"]) => Ok(List(_sessions.Values
                .Where(s => !query.TryGetValue("payment_intent", out var intent) || string.Equals(s.IntentId, intent, StringComparison.Ordinal))
                .Where(s => !query.TryGetValue("created[gte]", out var from) || s.CreatedAt.ToUnixTimeSeconds() >= long.Parse(from, CultureInfo.InvariantCulture))
                .Where(s => !query.TryGetValue("created[lt]", out var to) || s.CreatedAt.ToUnixTimeSeconds() < long.Parse(to, CultureInfo.InvariantCulture))
                .Select(s => ToJson(s, expandCharge: true)))),
            ("GET", ["v1", "checkout", "sessions", var id]) => Ok(ToJson(Current(id), expandCharge: true)),
            ("POST", ["v1", "checkout", "sessions", var id, "expire"]) => Expire(Current(id)),
            ("GET", ["v1", "refunds"]) => Ok(List(_refunds
                .Where(r => string.Equals(r.IntentId, query["payment_intent"], StringComparison.Ordinal)).Select(ToJson))),
            ("POST", ["v1", "refunds"]) => CreateRefund(form),
            ("GET", ["v1", "disputes"]) => Ok(List(_sessions.Values
                .Where(s => s.DisputeStatus is not null && string.Equals(s.ChargeId, query["charge"], StringComparison.Ordinal))
                .Select(s => new JsonObject
                {
                    ["id"] = $"dp_{s.Number}",
                    ["object"] = "dispute",
                    ["status"] = s.DisputeStatus,
                    ["amount"] = s.AmountTotal,
                    ["charge"] = s.ChargeId,
                    ["payment_intent"] = s.IntentId,
                }))),
            ("GET", ["v1", "payment_intents", var id]) => Ok(IntentJson(_sessions.Values.Single(s => string.Equals(s.IntentId, id, StringComparison.Ordinal)))),
            _ => throw new InvalidOperationException($"FakeStripe has no answer for {method} {path}."),
        };
    }

    private FakeSession CreateSession(Dictionary<string, string> form)
    {
        var lines = new List<FakeLine>();
        for (var i = 0; form.TryGetValue($"line_items[{i}][price_data][unit_amount]", out var amount); i++)
            lines.Add(new FakeLine(form[$"line_items[{i}][price_data][product_data][name]"],
                long.Parse(amount, CultureInfo.InvariantCulture) * long.Parse(form[$"line_items[{i}][quantity]"], CultureInfo.InvariantCulture)));
        var number = ++_ids;
        var session = new FakeSession
        {
            Number = number,
            Id = $"cs_test_{number}",
            OrderId = form["client_reference_id"],
            Lines = lines,
            Metadata = Metadata(form, "metadata"),
            IntentMetadata = Metadata(form, "payment_intent_data[metadata]"),
            CreatedAt = clock.GetCurrentInstant(),
            ExpiresAt = Instant.FromUnixTimeSeconds(long.Parse(form["expires_at"], CultureInfo.InvariantCulture)),
        };
        _sessions.Add(session.Id, session);
        return session;
    }

    /// <summary>Stripe closes a session by itself once its time is up.</summary>
    private FakeSession Current(string id)
    {
        var session = _sessions[id];
        if (string.Equals(session.Status, "open", StringComparison.Ordinal) && session.ExpiresAt <= clock.GetCurrentInstant())
            session.Status = "expired";
        return session;
    }

    private static (HttpStatusCode, string) Expire(FakeSession session)
    {
        if (!string.Equals(session.Status, "open", StringComparison.Ordinal))
            return (HttpStatusCode.BadRequest, Error("invalid_request_error", $"Only Checkout Sessions with a status in [\"open\"] can be expired. This Checkout Session has a status of {session.Status}."));
        session.Status = "expired";
        return Ok(SessionJson(session));
    }

    private (HttpStatusCode, string) CreateRefund(Dictionary<string, string> form)
    {
        var intent = form["payment_intent"];
        var amount = long.Parse(form["amount"], CultureInfo.InvariantCulture);
        var session = _sessions.Values.Single(s => string.Equals(s.IntentId, intent, StringComparison.Ordinal));
        if (amount > session.AmountTotal - RefundedOf(session))
            return (HttpStatusCode.BadRequest, Error("invalid_request_error", "Refund amount is greater than unrefunded amount on charge."));
        var refund = new FakeRefund(NextId("re"), intent, amount, "succeeded", Metadata(form, "metadata"));
        _refunds.Add(refund);
        return Ok(ToJson(refund));
    }

    private long RefundedOf(FakeSession session) =>
        _refunds.Where(r => string.Equals(r.IntentId, session.IntentId, StringComparison.Ordinal)).Sum(r => r.AmountMinor);

    private JsonObject ToJson(FakeSession session, bool expandCharge)
    {
        var json = SessionJson(session);
        json["payment_intent"] = session.PaidAt is null ? null
            : expandCharge ? IntentJson(session)
            : session.IntentId;
        return json;
    }

    private static JsonObject SessionJson(FakeSession session) => new()
    {
        ["id"] = session.Id,
        ["object"] = "checkout.session",
        ["status"] = session.Status,
        ["payment_status"] = session.PaymentStatus,
        ["url"] = string.Equals(session.Status, "open", StringComparison.Ordinal) ? session.Url : null,
        ["client_reference_id"] = session.OrderId,
        ["amount_total"] = session.AmountTotal,
        ["currency"] = "eur",
        ["created"] = session.CreatedAt.ToUnixTimeSeconds(),
        ["expires_at"] = session.ExpiresAt.ToUnixTimeSeconds(),
        ["metadata"] = ToJson(session.Metadata),
    };

    private JsonObject IntentJson(FakeSession session) => new()
    {
        ["id"] = session.IntentId,
        ["object"] = "payment_intent",
        ["status"] = session.IntentStatus,
        ["amount"] = session.AmountTotal,
        ["currency"] = "eur",
        ["metadata"] = ToJson(session.IntentMetadata),
        ["latest_charge"] = session.PaidAt is not { } paidAt ? null : new JsonObject
        {
            ["id"] = session.ChargeId,
            ["object"] = "charge",
            ["paid"] = true,
            ["amount"] = session.AmountTotal,
            ["amount_refunded"] = RefundedOf(session),
            ["created"] = paidAt.ToUnixTimeSeconds(),
            ["disputed"] = session.DisputeStatus is not null,
            ["payment_method_details"] = new JsonObject { ["type"] = "card" },
            ["balance_transaction"] = new JsonObject
            {
                ["id"] = $"txn_{session.Number}",
                ["object"] = "balance_transaction",
                ["fee"] = FakeSession.FeeMinor,
                ["currency"] = "eur",
            },
        },
    };

    private static JsonObject ToJson(FakeRefund refund) => new()
    {
        ["id"] = refund.Id,
        ["object"] = "refund",
        ["status"] = refund.Status,
        ["amount"] = refund.AmountMinor,
        ["currency"] = "eur",
        ["payment_intent"] = refund.IntentId,
        ["metadata"] = ToJson(refund.Metadata),
    };

    private static JsonObject ToJson(IReadOnlyDictionary<string, string> metadata) =>
        new(metadata.Select(m => KeyValuePair.Create(m.Key, (JsonNode?)m.Value)));

    private static JsonObject List(IEnumerable<JsonObject> data) => new()
    {
        ["object"] = "list",
        ["url"] = "/v1/list",
        ["has_more"] = false,
        ["data"] = new JsonArray([.. data]),
    };

    private string NextId(string prefix) => $"{prefix}_{++_ids}";

    private static Dictionary<string, string> Fields(string encoded) =>
        QueryHelpers.ParseQuery(encoded).ToDictionary(f => f.Key, f => f.Value.ToString(), StringComparer.Ordinal);

    private static Dictionary<string, string> Metadata(Dictionary<string, string> form, string prefix) =>
        form.Where(f => f.Key.StartsWith(prefix + "[", StringComparison.Ordinal))
            .ToDictionary(f => f.Key[(prefix.Length + 1)..^1], f => f.Value, StringComparer.Ordinal);

    private static (HttpStatusCode, string) Ok(JsonObject body) => (HttpStatusCode.OK, body.ToJsonString());

    private static string Error(string type, string message) =>
        new JsonObject { ["error"] = new JsonObject { ["type"] = type, ["message"] = message } }.ToJsonString();

    private static HttpResponseMessage Answer(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}

internal enum StripeFault
{
    /// <summary>A 500; nothing happened.</summary>
    ServerError,

    /// <summary>No answer in time; nothing happened.</summary>
    TimesOut,

    /// <summary>Stripe acted, and the connection dropped before its answer.</summary>
    LosesAnswer,
}

internal sealed record FakeLine(string Name, long AmountMinor);

internal sealed record FakeRefund(
    string Id, string IntentId, long AmountMinor, string Status, IReadOnlyDictionary<string, string> Metadata);

internal sealed class FakeSession
{
    public const long FeeMinor = 135;

    public required int Number { get; init; }
    public required string Id { get; init; }
    public required string OrderId { get; init; }
    public required IReadOnlyList<FakeLine> Lines { get; init; }
    public required IReadOnlyDictionary<string, string> Metadata { get; init; }
    public required IReadOnlyDictionary<string, string> IntentMetadata { get; init; }
    public required Instant CreatedAt { get; init; }
    public required Instant ExpiresAt { get; init; }

    public string Url => $"https://checkout.stripe.com/c/pay/{Id}";
    public string IntentId => $"pi_{Number}";
    public string ChargeId => $"ch_{Number}";
    public long AmountTotal => Lines.Sum(l => l.AmountMinor);

    public string Status { get; set; } = "open";
    public string PaymentStatus { get; set; } = "unpaid";
    public string IntentStatus { get; set; } = "requires_payment_method";
    public Instant? PaidAt { get; set; }
    public string? DisputeStatus { get; set; }
}
