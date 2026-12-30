using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Backdoor.Services;
using Humans.Issues.Contracts;
using Humans.Tasks.Contracts;
using Humans.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Humans.Web.Tests.Authorization;

/// <summary>Every MVC write is refused without an antiforgery token unless its caller holds no cookie to forge with.</summary>
public sealed class AntiforgeryRequestTests(NoDatabaseFactory factory) : IClassFixture<NoDatabaseFactory>
{
    private static readonly HashSet<string> SafeMethods =
        new(["GET", "HEAD", "OPTIONS", "TRACE"], StringComparer.OrdinalIgnoreCase);

    // The whole unchecked surface, in one place: a new exemption is a deliberate addition here.
    [HumansFact]
    public void WriteActions_WithoutTokenCheck_AreExplicitlyAllowlisted()
    {
        var actions = factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Where(AcceptsWrites)
            .ToList();
        actions.Should().HaveCountGreaterThan(400, "a sweep over nothing passes silently");

        actions.Where(a => !ChecksToken(a)).Select(a => $"{a.ControllerName}.{a.ActionName}").Should().BeEquivalentTo(
        [
            // Signed by the vendor, or carrying its shared secret.
            "BoxOfficeStripeWebhook.Receive",
            "HiEventsWebhook.Receive",
            "PretixWebhook.Receive",
            "StoreStripeWebhook.Receive",
            // Mail apps post it themselves; the link's token names the person.
            "Unsubscribe.OneClick",
            // API key in a header; BackdoorApiKeyAuthFilter never reads the cookie.
            "BackdoorIssues.Create",
            "BackdoorIssues.PostComment",
            "BackdoorIssues.SetGitHubIssue",
            "BackdoorIssues.UpdateAssignee",
            "BackdoorIssues.UpdateSection",
            "BackdoorIssues.UpdateStatus",
            "BackdoorTasks.Bulk",
            // The upload link in the address names the person; no cookie is read.
            "BackdoorUpload.Send",
            // Writes nothing. A refused or failed POST re-executes here as a POST.
            "Home.Error",
        ]);
    }

    [HumansFact]
    public async Task FormPost_WithToken_IsAccepted()
    {
        using var client = CreateClient();
        var token = await ReadTokenAsync(client);

        var response = await client.PostAsync("/Language/SetLanguage", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("culture", "es"),
        ]));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [HumansFact]
    public async Task ScriptPost_WithTokenHeader_IsAccepted()
    {
        using var client = CreateClient();
        var token = await ReadTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/timezone");
        request.Content = JsonContent.Create(new { timeZone = "Europe/Madrid" });
        request.Headers.Add("RequestVerificationToken", token);

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [HumansFact]
    public async Task ScriptPost_WithoutToken_IsRefused()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/timezone", new { timeZone = "Europe/Madrid" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [HumansTheory]
    [InlineData("/Language/SetLanguage")]
    [InlineData("/Home/Privacy")] // No verb of its own, so it answers a POST too.
    public async Task FormPost_WithoutToken_ShowsTheErrorPage(string path)
    {
        using var client = CreateClient();

        var response = await client.PostAsync(path, new FormUrlEncodedContent([new("culture", "es")]));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("<html");
    }

    // Each status is the endpoint's own answer to an unconfigured secret or a missing key; the token check's would be 400.
    [HumansTheory]
    [InlineData("/BoxOffice/StripeWebhook", HttpStatusCode.ServiceUnavailable)]
    [InlineData("/HiEvents/Webhook", HttpStatusCode.ServiceUnavailable)]
    [InlineData("/Pretix/Webhook", HttpStatusCode.ServiceUnavailable)]
    [InlineData("/Store/StripeWebhook", HttpStatusCode.ServiceUnavailable)]
    // Not MVC, so the filter never sees them: the MCP server and the screen-size beacon.
    [InlineData("/mcp", HttpStatusCode.Unauthorized)]
    [InlineData("/api/client-metrics", HttpStatusCode.NoContent)]
    public async Task ExemptWrite_WithoutToken_ReachesTheEndpoint(string path, HttpStatusCode expected)
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(path, new { screenWidth = 1, screenHeight = 1 });

        response.StatusCode.Should().Be(expected);
    }

    // OpenIddict answers this one itself, before any endpoint runs.
    [HumansFact]
    public async Task OAuthExchange_WithoutToken_IsAnswered()
    {
        using var client = CreateClient();

        var response = await client.PostAsync("/api/backdoor/oauth/token", new FormUrlEncodedContent([]));

        (await response.Content.ReadAsStringAsync()).Should().Contain("\"error\"");
    }

    // Both gates run for a real key: the key filter first, then the token check. Without a key only the first would.
    [HumansFact]
    public async Task BackdoorWrites_WithKeyOnly_ReachTheirService()
    {
        var keys = Substitute.For<IBackdoorApiKeyService>();
        keys.ResolveOwnerAsync("key", Arg.Any<CancellationToken>()).Returns(new BackdoorKeyOwner(Guid.NewGuid(), []));
        keys.AdmitsAsync(Arg.Any<Guid>(), Arg.Any<BackdoorScope>(), Arg.Any<CancellationToken>()).Returns(true);
        var issues = Substitute.For<IIssueTriage>();
        var tasks = Substitute.For<ITaskWrite>();
        tasks.BulkLoadAsync(Arg.Any<BulkLoadRequest>(), Arg.Any<CancellationToken>()).Returns(new BulkLoadResult([], [], DryRun: false));
        await using var keyed = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(keys).AddSingleton(issues).AddSingleton(tasks);
            // The Shell's own reads the owner's roles from the database.
            services.AddSingleton<IClaimsTransformation, NoopClaimsTransformation>();
        }));
        using var client = keyed.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "key");
        const string issue = "/api/backdoor/issues/3f0c8a52-6a0e-4a53-9a50-7f4d1f0a9f11";

        await client.PostAsJsonAsync("/api/backdoor/issues",
            new { reporterUserId = Guid.NewGuid(), category = "Bug", title = "Title", description = "Description" });
        await client.PostAsJsonAsync($"{issue}/comments", new { content = "Comment" });
        await client.PatchAsJsonAsync($"{issue}/status", new { status = "Open" });
        await client.PatchAsJsonAsync($"{issue}/assignee", new { assigneeUserId = (Guid?)null });
        await client.PatchAsJsonAsync($"{issue}/section", new { section = "Issues" });
        await client.PatchAsJsonAsync($"{issue}/github-issue", new { gitHubIssueNumber = 1 });
        await client.PostAsJsonAsync("/api/backdoor/tasks/bulk", new { tasks = Array.Empty<object>() });

        issues.ReceivedCalls().Concat(tasks.ReceivedCalls()).Select(c => c.GetMethodInfo().Name).Should().BeEquivalentTo(
        [
            nameof(IIssueTriage.CreateIssueAsync),
            nameof(IIssueTriage.PostCommentAsync),
            nameof(IIssueTriage.UpdateStatusAsync),
            nameof(IIssueTriage.UpdateAssigneeAsync),
            nameof(IIssueTriage.UpdateSectionAsync),
            nameof(IIssueTriage.SetGitHubIssueNumberAsync),
            nameof(ITaskWrite.BulkLoadAsync),
        ]);
    }

    private HttpClient CreateClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> ReadTokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/Account/Login");
        return Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]{0,200}value=\"(?<token>[^\"]+)\"",
            RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2)).Groups["token"].Value;
    }

    /// <summary>An action with no verb attribute answers every method.</summary>
    private static bool AcceptsWrites(ControllerActionDescriptor action)
    {
        var verbs = action.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods).ToList();
        return verbs is not { Count: > 0 } || verbs.Exists(v => !SafeMethods.Contains(v));
    }

    /// <summary>MVC lets the last antiforgery filter decide: the narrowest scope wins.</summary>
    private static bool ChecksToken(ControllerActionDescriptor action) =>
        action.FilterDescriptors.OrderBy(f => f.Order).ThenBy(f => f.Scope).Select(f => f.Filter)
            .LastOrDefault(f => f is ValidateAntiForgeryTokenAttribute or AutoValidateAntiforgeryTokenAttribute or IgnoreAntiforgeryTokenAttribute)
            is ValidateAntiForgeryTokenAttribute or AutoValidateAntiforgeryTokenAttribute;
}
