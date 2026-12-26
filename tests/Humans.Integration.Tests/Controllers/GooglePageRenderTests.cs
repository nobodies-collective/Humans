using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Controllers;

/// <summary>Renders Google's pages through the real app.</summary>
/// <remarks>
/// A missing <c>ProjectReference</c> in <c>Humans.Web.csproj</c> leaves the section undiscovered and every route a
/// 404 while the build and the rest of the suite pass; only this catches it. The access matrix renders empty on
/// <c>/Google</c> (no section contributes a "Google" key), so only the absence of literal markup is assertable.
/// </remarks>
public class GooglePageRenderTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private static readonly string[] AdminPages =
    [
        "/Google",
        // /Google/SyncSettings has no GET: the form lives at /Settings#google-sync.
        "/Google/Sync",
        "/Google/AllGroups",
        "/Google/Accounts",
        "/Google/SyncOutbox",
        "/Google/EmailFlagViolations",
    ];

    /// <summary>
    /// These read their model from TempData and redirect without it. A 302 from the action versus a 404 from the router
    /// is the distinction this file exists for.
    /// </summary>
    private static readonly string[] TempDataBackedPages =
    [
        "/Google/SyncResults",
        "/Google/GroupSettingsResults",
        "/Google/EmailRenames",
    ];

    private const string TeamResourcesPage = "/Google/Teams/dev-test-department/Resources";

    [HumansFact(Timeout = 300000)]
    public async Task AdminPages_Render_BindTagHelpers()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        foreach (var url in AdminPages)
        {
            // A 200 also proves /Google's invoke-by-name of AccessMatrix resolves: a miss throws.
            var response = await Client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {url} must render");

            var html = await response.Content.ReadAsStringAsync();

            html.Should().NotContain("-view-component", $"GET {url} has a ReSharper-rewritten vc tag");
        }
    }

    [HumansFact(Timeout = 120000)]
    public async Task TempDataPages_EachOne_RoutesToAction()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        foreach (var url in TempDataBackedPages)
        {
            var response = await Client.GetAsync(url);

            response.StatusCode.Should().Be(HttpStatusCode.Redirect,
                $"GET {url} must reach the action and be redirected by it, not 404 from the router");
            response.Headers.Location?.ToString().Should().Contain("/Google",
                $"GET {url} must redirect to the section's own index");
        }
    }

    [HumansFact(Timeout = 120000)]
    public async Task TeamResourcesPage_Renders_UsesOwnResourceSet()
    {
        // A wrong manifest prefix degrades every string to its raw key without failing anything else, so assert the
        // resolved English value.
        await SignInWithTeamAsync();

        var response = await Client.GetAsync(TeamResourcesPage);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Drive folders", "Google_TeamResources_DriveFolders must resolve out of GoogleResource");
    }

    [HumansFact(Timeout = 120000)]
    public async Task TeamResourcesPage_Spanish_UsesSatelliteAssembly()
    {
        // Only Spanish proves the satellites shipped. Accept-Language doesn't reach a signed-in user, so switch the way
        // the UI does.
        await SignInWithTeamAsync();

        var switcherPage = await (await Client.GetAsync(TeamResourcesPage)).Content.ReadAsStringAsync();
        var token = ExtractAntiForgeryToken(switcherPage);
        token.Should().NotBeNullOrEmpty();
        await Client.PostAsync("/Language/SetLanguage", new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("__RequestVerificationToken", token),
                new KeyValuePair<string, string>("culture", "es"),
            ]));

        var response = await Client.GetAsync(TeamResourcesPage);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var html = await response.Content.ReadAsStringAsync();
        // HtmlEncoder escapes non-ASCII, so an accented value would fail on a correct page.
        html.Should().Contain("Carpetas de Drive", "the section's .es satellite must reach the host's probing path");
    }

    [HumansFact(Timeout = 120000)]
    public async Task GoogleAdminPages_Unprivileged_IsDenied()
    {
        // Cookie auth redirects an authenticated-but-unauthorized request to AccessDeniedPath: a 302, not a 403.
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer);

        var response = await Client.GetAsync("/Google/AllGroups");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect,
            "AdminOnly in Shell must still gate the section's controller");
    }

    /// <summary>The coordinator persona's sign-in creates the team; the admin may open its resources.</summary>
    private async Task SignInWithTeamAsync()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Coordinator);
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
    }

    private static string? ExtractAntiForgeryToken(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]{0,200}value=\"(?<token>[^\"]+)\"",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
                | System.Text.RegularExpressions.RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(2));
        return match.Success ? match.Groups["token"].Value : null;
    }
}
