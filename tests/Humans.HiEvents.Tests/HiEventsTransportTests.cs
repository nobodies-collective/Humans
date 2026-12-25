using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Humans.HiEvents.Services;
using Humans.Stripe.Contracts;
using Humans.Tickets.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.HiEvents.Tests;

/// <summary>What a call sends and how each way it can fail reaches Tickets.</summary>
public class HiEventsTransportTests
{
    private static readonly Instant Now = Instant.FromUtc(2027, 1, 2, 10, 0);

    [HumansFact]
    public async Task Status_AnyCall_SendsApiHeaders()
    {
        var hiEvents = new StubHandler(_ => Json(HttpStatusCode.OK, PaidOrder()));

        await Platform(hiEvents).GetStatusAsync("7:42");

        var request = hiEvents.Requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri("https://tickets.example/api/events/7/orders/42"));
        request.Headers.Authorization!.ToString().Should().Be("Bearer key");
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
        var hiEvents = new StubHandler(_ => Json(status, new { message = "why" }));

        var read = () => Platform(hiEvents).GetStatusAsync("7:42");

        var failure = (await read.Should().ThrowAsync<HttpRequestException>()).Which;
        failure.StatusCode.Should().Be(status);
        failure.Message.Should().Contain(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture)).And.Contain("why");
        hiEvents.Requests.Should().ContainSingle();
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Create_FailedAnswer_NeverPostsTwice(HttpStatusCode status)
    {
        var hiEvents = new StubHandler(request => request.Method == HttpMethod.Get ? Products() : Json(status, new { message = "why" }));

        var create = () => Platform(hiEvents).CreateOrderAsync(OneTicket());

        (await create.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
        Posts(hiEvents).Should().Be(1);
    }

    [HumansFact]
    public async Task Create_ConnectionDrops_NeverPostsTwice()
    {
        var hiEvents = new StubHandler(request =>
            request.Method == HttpMethod.Get ? Products() : throw new HttpRequestException("connection reset"));

        var create = () => Platform(hiEvents).CreateOrderAsync(OneTicket());

        await create.Should().ThrowAsync<HttpRequestException>();
        Posts(hiEvents).Should().Be(1);
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Refund_FailedAnswer_ThrowsWithoutPostingTwice(HttpStatusCode status)
    {
        var hiEvents = new StubHandler(_ => Json(status, new { message = "why" }));

        var refund = () => Platform(hiEvents).RefundAsync(new RefundRequest(Guid.NewGuid(), "7:42", 22500, "Resold"));

        (await refund.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
        Posts(hiEvents).Should().Be(1);
    }

    [HumansFact]
    public async Task Status_CallerCancels_ThrowsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var hiEvents = new StubHandler(_ => Json(HttpStatusCode.OK, PaidOrder())) { BeforeAnswer = caller.CancelAsync };

        var read = () => Platform(hiEvents).GetStatusAsync("7:42", caller.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>Tickets lets every cancellation through its catch blocks, so a slow platform must not look like one.</summary>
    [HumansFact]
    public async Task Status_PlatformTimesOut_ThrowsFailedCall()
    {
        var hiEvents = new StubHandler(_ => Json(HttpStatusCode.OK, PaidOrder())) { Hangs = true };

        var read = () => Platform(hiEvents, timeout: TimeSpan.FromMilliseconds(50)).GetStatusAsync("7:42");

        (await read.Should().ThrowAsync<HttpRequestException>()).WithMessage("*timed out*")
            .WithInnerException<TaskCanceledException>();
        hiEvents.Requests.Should().ContainSingle();
    }

    [HumansFact]
    public async Task Check_ConnectionFails_FindingSaysWhy()
    {
        var hiEvents = new StubHandler(_ => throw new HttpRequestException("No such host is known. (tickets.example:443)"));

        var findings = await Platform(hiEvents).CheckAsync(null);

        findings.Should().Contain(f => !f.Ok && f.Text.Contains("could not be read") && f.Text.Contains("No such host is known"));
    }

    private static HiEventsPlatform Platform(StubHandler hiEvents, TimeSpan? timeout = null)
    {
        var stripe = Substitute.For<IStripeService>();
        stripe.CheckAccountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        return new(new HttpClient(hiEvents) { Timeout = timeout ?? TimeSpan.FromSeconds(30) },
            Options.Create(new HiEventsSettings { ApiUrl = "https://tickets.example/api", ApiKey = "key" }),
            new FakeClock(Now), NullLogger<HiEventsPlatform>.Instance, stripe);
    }

    private static int Posts(StubHandler hiEvents) => hiEvents.Requests.Count(r => r.Method == HttpMethod.Post);

    private static PlatformOrderRequest OneTicket() => new(
        Guid.NewGuid(), "7", "Ana Buyer", "ana@example.org", "EUR", "es",
        [new PlatformOrderLine(OrderLineKind.Ticket, "General", 22500, 0.10m, "Ana Buyer")],
        Now + Duration.FromMinutes(30), new Uri("https://humans.example/Tickets/Return"));

    private static HttpResponseMessage Products() => Json(HttpStatusCode.OK, new
    {
        data = new[] { new { id = 100, product_type = "TICKET", is_hidden = true } },
        meta = new { last_page = 1, total = 1 },
    });

    private static object PaidOrder() => new
    {
        data = new { id = 42, status = "COMPLETED", payment_status = "PAYMENT_RECEIVED", currency = "EUR", total_gross = 225m },
    };

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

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
