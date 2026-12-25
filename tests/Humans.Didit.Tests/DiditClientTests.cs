using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Humans.Didit.Contracts;
using Humans.Didit.Services;
using Microsoft.Extensions.Options;
using NodaTime;
using Xunit;

namespace Humans.Didit.Tests;

/// <summary>Didit's v3 wire shapes, read into the boundary types; birth date read, document name never.</summary>
public sealed class DiditClientTests
{
    private const string SessionId = "4c5c7f3a-1f82-4f3b-8d8e-1a8d2d2f9b7a";
    private static readonly Guid Member = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static DiditDecision Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return DiditClient.Parse(doc.RootElement, SessionId);
    }

    private static string Decision(string status, string warnings = "[]") => $$"""
        {"session_id":"{{SessionId}}","status":"{{status}}","vendor_data":"{{Member}}",
         "id_verifications":[{"status":"Approved","date_of_birth":"2003-05-17","first_name":"Ana","last_name":"García",
                              "warnings":{{warnings}}}]}
        """;

    [HumansFact]
    public void Parse_Approved_ReadsDecision()
    {
        var decision = Parse(Decision("Approved"));

        decision.Should().Be(new DiditDecision(SessionId, Member, DiditStatus.Approved, new LocalDate(2003, 5, 17), false));
    }

    [HumansFact]
    public void Parse_UpperCaseApproved_IsApproved() =>
        Parse(Decision("APPROVED")).Status.Should().Be(DiditStatus.Approved);

    [HumansFact]
    public void Parse_NameMismatchWarning_FlagsMismatch() =>
        Parse(Decision("In Review", """[{"risk":"FULL_NAME_MISMATCH_WITH_PROVIDED","log_type":"warning"}]"""))
            .NameMismatch.Should().BeTrue();

    [HumansFact]
    public void Parse_OtherWarning_NoMismatch() =>
        Parse(Decision("In Review", """[{"risk":"DOB_MISMATCH_WITH_PROVIDED","log_type":"warning"}]"""))
            .NameMismatch.Should().BeFalse();

    [HumansFact]
    public void Parse_InReview_IsPending() => Parse(Decision("In Review")).Status.Should().Be(DiditStatus.Pending);

    [HumansFact]
    public void Parse_Abandoned_IsDeclined() => Parse(Decision("Abandoned")).Status.Should().Be(DiditStatus.Declined);

    [HumansFact]
    public void Parse_ForeignVendorData_HasNoUser() =>
        Parse("""{"status":"Approved","vendor_data":"user-123","id_verifications":null}""")
            .Should().Be(new DiditDecision(SessionId, null, DiditStatus.Approved, null, false));

    [HumansFact]
    public async Task GetDecision_NotAGuid_ReturnsNullWithoutCalling()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, "{}");

        var decision = await NewClient(handler).GetDecisionAsync("../../admin");

        decision.Should().BeNull();
        handler.Requests.Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetDecision_UnknownSession_ReturnsNull()
    {
        var handler = new RecordingHandler(HttpStatusCode.NotFound, """{"detail":"Not found."}""");

        (await NewClient(handler).GetDecisionAsync(SessionId)).Should().BeNull();
    }

    [HumansFact]
    public async Task Start_Session_SendsExpectedName()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created,
            $$"""{"session_id":"{{SessionId}}","url":"https://verify.didit.me/session/abc","status":"Not Started"}""");

        var session = await NewClient(handler).StartAsync(new DiditSessionRequest(
            Member, "Ana", "García", new Uri("https://humans.test/YoungAdult/Result"), "es"));

        session.Should().Be(new DiditSession(SessionId, new Uri("https://verify.didit.me/session/abc")));
        var (request, body) = handler.Requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri("https://verification.didit.me/v3/session/"));
        request.Headers.GetValues("x-api-key").Should().Equal("key");
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("workflow_id").GetString().Should().Be("workflow");
        json.RootElement.GetProperty("vendor_data").GetString().Should().Be(Member.ToString());
        json.RootElement.GetProperty("expected_details").GetProperty("last_name").GetString().Should().Be("García");
    }

    [HumansFact]
    public async Task Start_NoApiKey_ThrowsNamingTheKey()
    {
        var client = new DiditClient(new HttpClient(new RecordingHandler(HttpStatusCode.OK, "{}")),
            Options.Create(new DiditOptions { WorkflowId = "workflow" }));

        var act = () => client.StartAsync(new DiditSessionRequest(
            Member, "Ana", "García", new Uri("https://humans.test/"), "en"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Didit:ApiKey is not set.");
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task GetDecision_FailedAnswer_ThrowsWithoutPersonalData(HttpStatusCode status)
    {
        var handler = new RecordingHandler(status, Decision("Approved"));

        var read = () => NewClient(handler).GetDecisionAsync(SessionId);

        var failure = (await read.Should().ThrowAsync<HttpRequestException>()).Which;
        failure.StatusCode.Should().Be(status);
        failure.ToString().Should().NotContain("2003-05-17").And.NotContain("García");
        var (request, _) = handler.Requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri($"https://verification.didit.me/v3/session/{SessionId}/decision/"));
        request.Headers.GetValues("x-api-key").Should().Equal("key");
    }

    [HumansTheory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Start_FailedAnswer_NeverPostsTwice(HttpStatusCode status)
    {
        var handler = new RecordingHandler(status, "{}");

        var start = () => NewClient(handler).StartAsync(new DiditSessionRequest(
            Member, "Ana", "García", new Uri("https://humans.test/YoungAdult/Result"), "es"));

        (await start.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
        handler.Requests.Should().ContainSingle();
    }

    [HumansFact]
    public async Task GetDecision_CallerCancels_ThrowsCancellation()
    {
        using var caller = new CancellationTokenSource();
        var handler = new RecordingHandler(HttpStatusCode.OK, Decision("Approved")) { BeforeAnswer = caller.CancelAsync };

        var read = () => NewClient(handler).GetDecisionAsync(SessionId, caller.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    private static DiditClient NewClient(RecordingHandler handler) =>
        new(new HttpClient(handler), Options.Create(new DiditOptions { ApiKey = "key", WorkflowId = "workflow" }));

    private sealed class RecordingHandler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];
        public Func<Task>? BeforeAnswer { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Requests.Add((request, body));
            if (BeforeAnswer is not null) await BeforeAnswer();
            ct.ThrowIfCancellationRequested();
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
