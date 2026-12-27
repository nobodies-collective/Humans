using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Controllers;

/// <summary>Renders every Scanner page through the real app.</summary>
/// <remarks>
/// Failures render as a 200 with degraded content: unbound tags ship as markup, and the RCL's JS modules can lose their
/// <c>?v=</c> hash silently.
/// </remarks>
public class ScannerPageRenderTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string BarcodeJsPath = "/_content/Humans.Scanner/js/scanner/barcode.js";
    private const string TicketsJsPath = "/_content/Humans.Scanner/js/scanner/tickets.js";

    private static (string Url, string Copy)[] Pages =>
    [
        ("/Scanner", "Camera tools for ticket staff"),
        ("/Scanner/Barcode", "Barcode scanner"),
        ("/Scanner/Tickets", "Scan a ticket to see"),
    ];

    [HumansFact(Timeout = 120000)]
    public async Task ScannerPages_Render_ApplyTagHelpers()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        foreach (var (url, copy) in Pages)
        {
            var response = await Client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {url} must render");

            var html = await response.Content.ReadAsStringAsync();
            html.Should().Contain(copy, $"GET {url} must render its own copy");
        }
    }

    [HumansFact(Timeout = 120000)]
    public async Task TicketCard_Renders_StubComponent()
    {
        // The only section view using <vc:ticket-stub>; a Shell-resident component would be inert here. The not-found
        // branch proves the partial renders; the found branch needs a seeded ticket.
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        var response = await Client.GetAsync("/Scanner/Tickets/Card?barcode=no-such-barcode");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("no-such-barcode");
        html.Should().Contain("No ticket found for this code");
    }

    [HumansFact(Timeout = 120000)]
    public async Task ScannerPages_StaticAssets_HaveCacheHash()
    {
        // The modules go through IFileVersionProvider because asp-append-version can't reach an ES module import.
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        foreach (var (url, asset) in new[]
                 {
                     ("/Scanner/Barcode", BarcodeJsPath),
                     ("/Scanner/Tickets", TicketsJsPath),
                 })
        {
            var html = await (await Client.GetAsync(url)).Content.ReadAsStringAsync();
            html.Should().Contain($"{asset}?v=", $"GET {url} must cache-bust {asset}");
        }
    }

    [HumansFact(Timeout = 120000)]
    public async Task StaticAssets_Served_FromOwnRCL()
    {

        foreach (var asset in new[] { BarcodeJsPath, TicketsJsPath })
        {
            var response = await Client.GetAsync(asset);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {asset} must be served");
        }
    }
}
