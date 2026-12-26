using System.Net;
using System.Text;
using AwesomeAssertions;
using Humans.Pretix.Services;
using Humans.Tickets.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using Xunit;
using static Humans.Pretix.Tests.PretixTestHost;

namespace Humans.Pretix.Tests;

/// <summary>What a call sends and how each way it can fail reaches Tickets.</summary>
public class PretixTransportTests
{
    private const string OrderId = "nowhere2027/ABCDEFGHJKLMNPQR";
    private const string OrderPath = Api + "orders/ABCDEFGHJKLMNPQR/";

    [HumansFact]
    public async Task Status_AnyCall_SendsApiHeaders()
    {
        var pretix = new StubHandler(_ => Json(HttpStatusCode.OK, Order("ABCDEFGHJKLMNPQR")));

        await Platform(pretix).GetStatusAsync(OrderId);

        var request = pretix.Requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri("https://pretix.test" + OrderPath));
        request.Headers.Authorization!.ToString().Should().Be("Token tok");
        request.Headers.Accept.Should().ContainSingle().Which.MediaType.Should().Be("application/json");
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Status_FailedAnswer_ThrowsItWithoutRetry(HttpStatusCode status)
    {
        var pretix = new StubHandler(_ => Json(status, new { detail = "why" }));

        var read = () => Platform(pretix).GetStatusAsync(OrderId);

        var failure = (await read.Should().ThrowAsync<HttpRequestException>()).Which;
        failure.StatusCode.Should().Be(status);
        failure.Message.Should().Contain(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture)).And.Contain("why");
        pretix.Requests.Should().ContainSingle();
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Create_FailedAnswer_NeverPostsTwice(HttpStatusCode status)
    {
        var pretix = CreatingPretix(() => Json(status, new { detail = "why" }));

        var create = () => Platform(pretix).CreateOrderAsync(OneTicket());

        (await create.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
        Posts(pretix, Api + "orders/").Should().Be(1);
    }

    [HumansFact]
    public async Task Create_ConnectionDrops_NeverPostsTwice()
    {
        var pretix = CreatingPretix(() => throw new HttpRequestException("connection reset"));

        var create = () => Platform(pretix).CreateOrderAsync(OneTicket());

        await create.Should().ThrowAsync<HttpRequestException>();
        Posts(pretix, Api + "orders/").Should().Be(1);
    }

    [HumansFact]
    public async Task Refund_ConnectionDrops_ThrowsWithoutPostingTwice()
    {
        var refundId = Guid.NewGuid();
        var pretix = RefundingPretix(refundId, () => throw new HttpRequestException("connection reset"));

        var refund = () => Platform(pretix).RefundAsync(new RefundRequest(refundId, OrderId, 22500, "Resold"));

        await refund.Should().ThrowAsync<HttpRequestException>();
        Posts(pretix, OrderPath + "payments/1/refund/").Should().Be(1);
    }

    [HumansFact]
    public async Task Refund_RateLimited_FailsWithoutPostingTwice()
    {
        var refundId = Guid.NewGuid();
        var pretix = RefundingPretix(refundId, () => Json(HttpStatusCode.TooManyRequests, new { detail = "slow down" }));

        var result = await Platform(pretix).RefundAsync(new RefundRequest(refundId, OrderId, 22500, "Resold"));

        result.State.Should().Be(RefundState.Failed);
        Posts(pretix, OrderPath + "payments/1/refund/").Should().Be(1);
    }

    [HumansFact]
    public async Task Status_CallerCancels_ThrowsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var pretix = new StubHandler(_ => Json(HttpStatusCode.OK, new { })) { BeforeAnswer = caller.CancelAsync };

        var read = () => Platform(pretix).GetStatusAsync(OrderId, caller.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>Tickets lets every cancellation through its catch blocks, so a slow platform must not look like one.</summary>
    [HumansFact]
    public async Task Status_PlatformTimesOut_ThrowsFailedCall()
    {
        var pretix = new StubHandler(_ => Json(HttpStatusCode.OK, Order("ABCDEFGHJKLMNPQR"))) { Hangs = true };

        var read = () => Platform(pretix, timeout: TimeSpan.FromMilliseconds(50)).GetStatusAsync(OrderId);

        (await read.Should().ThrowAsync<HttpRequestException>()).WithMessage("*timed out*")
            .WithInnerException<TaskCanceledException>();
        pretix.Requests.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Check_ConnectionFails_FindingSaysWhy()
    {
        var pretix = new StubHandler(_ => throw new HttpRequestException("No such host is known. (pretix.test:443)"));

        var findings = await Platform(pretix).CheckAsync(null);

        findings.Should().Contain(f => !f.Ok && f.Text.Contains("could not be read") && f.Text.Contains("No such host is known"));
    }

    private static PretixPlatform Platform(StubHandler pretix, TimeSpan? timeout = null) =>
        new(new HttpClient(pretix) { Timeout = timeout ?? TimeSpan.FromSeconds(30) }, Options.Create(PretixTestHost.Settings()),
            NullLogger<PretixPlatform>.Instance, NoStripeAccount());

    private static int Posts(StubHandler pretix, string path) => pretix.Requests.Count(r =>
        r.Method == HttpMethod.Post && string.Equals(r.RequestUri!.AbsolutePath, path, StringComparison.Ordinal));

    private static PlatformOrderRequest OneTicket() => new(
        Guid.NewGuid(), "nowhere2027", "Ana Buyer", "ana@example.org", "EUR", "es",
        [new PlatformOrderLine(OrderLineKind.Ticket, "General", 22500, 0.10m, "Ana Buyer")],
        Instant.FromUtc(2027, 1, 2, 10, 30), new Uri("https://humans.example/Tickets/Return"));

    private static StubHandler CreatingPretix(Func<HttpResponseMessage> orderAnswer) => new(request =>
        request.Method == HttpMethod.Post ? orderAnswer()
        : request.RequestUri!.AbsolutePath.EndsWith("/items/", StringComparison.Ordinal)
            ? Json(HttpStatusCode.OK, new
            {
                results = new object[] { new { id = 7, internal_name = "humans-ticket" }, new { id = 8, internal_name = "humans-donation" } },
            })
            : Json(HttpStatusCode.OK, new { currency = "EUR", live = true, testmode = false }));

    /// <summary>The refund's fee is already on the order, so the refund call is the only write.</summary>
    private static StubHandler RefundingPretix(Guid refundId, Func<HttpResponseMessage> refundAnswer) => new(request =>
        request.RequestUri!.AbsolutePath.EndsWith("/refund/", StringComparison.Ordinal) ? refundAnswer()
        : Json(HttpStatusCode.OK, Order("ABCDEFGHJKLMNPQR", status: "p", total: 775m,
            fees: [new { id = 4, fee_type = "other", value = "-225.00", canceled = false, internal_type = $"humans-refund:{refundId:D}" }],
            payments: [new { local_id = 1, state = "confirmed", amount = "1000.00", provider = "stripe", payment_date = "2027-01-01T10:00:00+00:00" }])));

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public Func<Task>? BeforeAnswer { get; init; }
        public bool Hangs { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            if (BeforeAnswer is not null) await BeforeAnswer();
            if (Hangs) await Task.Delay(Timeout.Infinite, ct);
            ct.ThrowIfCancellationRequested();
            return answer(request);
        }
    }
}
