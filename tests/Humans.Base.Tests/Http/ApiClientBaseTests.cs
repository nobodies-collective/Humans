using System.Net;
using AwesomeAssertions;
using Humans.Base.Http;
using Xunit;

namespace Humans.Base.Tests.Http;

/// <summary>The failures a client gets when it brings no exception types of its own.</summary>
public sealed class ApiClientBaseTests
{
    [HumansTheory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Send_FailedAnswer_KeepsStatus(HttpStatusCode status)
    {
        var client = new VendorClient((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("ana@example.org") }));

        var failure = (await client.Invoking(c => c.CallAsync()).Should().ThrowAsync<HttpRequestException>()).Which;

        failure.StatusCode.Should().Be(status);
        failure.Message.Should().StartWith("Vendor CallAsync: ").And.NotContain("ana@example.org");
    }

    [HumansFact]
    public async Task Send_ConnectionFails_SaysWhy()
    {
        var client = new VendorClient((_, _) => throw new HttpRequestException("No such host is known."));

        var failure = (await client.Invoking(c => c.CallAsync()).Should().ThrowAsync<HttpRequestException>()).Which;

        failure.StatusCode.Should().BeNull();
        failure.Message.Should().Be("Vendor CallAsync: send failed. No such host is known.");
    }

    [HumansFact]
    public async Task Send_VendorTooSlow_IsFailedCall()
    {
        var client = new VendorClient(HangAsync, TimeSpan.FromMilliseconds(50));

        await client.Invoking(c => c.CallAsync()).Should().ThrowAsync<HttpRequestException>().WithMessage("Vendor CallAsync: timed out.*");
    }

    [HumansFact]
    public async Task Send_CallerCancels_IsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var client = new VendorClient(async (_, ct) =>
        {
            await caller.CancelAsync();
            return await HangAsync(null!, ct);
        });

        await client.Invoking(c => c.CallAsync(caller.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    private static async Task<HttpResponseMessage> HangAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException("unreachable");
    }

    private sealed class VendorClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer, TimeSpan? timeout = null)
        : ApiClientBase(new HttpClient(new Handler(answer)) { Timeout = timeout ?? TimeSpan.FromSeconds(30) }, "https://vendor.test/")
    {
        protected override string ApiName => "Vendor";

        public async Task CallAsync(CancellationToken ct = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "things");
            using var response = await SendAsync(request, ct);
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => answer(request, ct);
    }
}
