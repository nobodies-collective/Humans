using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Gate.Domain;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tickets.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Humans.Integration.Tests.TicketFlows;

/// <summary>The ticket in the guest's mail, the shared terminal that scans it, and the entry it buys.</summary>
public sealed partial class TicketGateFlowTests(HumansTestDatabase database) : TicketsFlowTestBase(database)
{
    [HumansFact]
    public async Task Scan_ManyLanesAtOnce_AdmitsOnce()
    {
        var settingsId = await OpenSalesAsync();
        var ticket = await AdultTicketAsync(await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId));
        var gate = await OpenGateAsync(settingsId);
        await gate.TokenAsync();

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AdmitAsync(gate, ticket.Barcode)));

        var scans = await ScansAsync(ticket.Barcode);
        scans.Should().HaveCount(6);
        scans.Where(s => s.Verdict != GateVerdict.RejectedDuplicate).Should().ContainSingle()
            .Which.Verdict.Should().Be(GateVerdict.Admitted);
    }

    [HumansFact]
    public async Task ReportUndo_ReasonGiven_LetsTicketInAgain()
    {
        var settingsId = await OpenSalesAsync();
        var ticket = await AdultTicketAsync(await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId));
        var gate = await OpenGateAsync(settingsId);
        await AdmitAsync(gate, ticket.Barcode);
        var admit = (await ScansAsync(ticket.Barcode)).Single();
        var settings = await FromTicketsAsync(r => r.GetTicketingSettingsAsync(settingsId));
        admit.EventSettingsId.Should().Be(settings!.EventSettingsId);

        await gate.PostAsync("/Gate/Report/Undo", ("scanId", admit.Id.ToString()), ("reason", " "));
        (await ScansAsync(ticket.Barcode)).Single().IsLiveAdmit.Should().BeTrue("an undo needs a written reason");

        await gate.PostAsync("/Gate/Report/Undo", ("scanId", admit.Id.ToString()), ("reason", "Scanned the wrong phone"));
        await AdmitAsync(gate, ticket.Barcode);

        var scans = await ScansAsync(ticket.Barcode);
        scans.Select(s => (s.Verdict, s.IsLiveAdmit, s.UndoReason)).Should().BeEquivalentTo(
        [
            (GateVerdict.Admitted, false, (string?)"Scanned the wrong phone"),
            (GateVerdict.Admitted, true, null),
        ]);
    }

    [HumansFact]
    public async Task TerminalPassword_Changed_EndsOpenSession()
    {
        // The app looks at the password's stamp every half hour; here, on every request.
        Factory.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval = TimeSpan.Zero;
        var team = await Money.CreateMemberAsync("Tea", TicketsRoles.TicketsAdmin);
        await team.PostAsync("/Tickets/Admin/Gate/SetPassword", ("password", "First-gate-pass-1"));
        using var terminal = await SignInTerminalAsync("First-gate-pass-1");
        (await terminal.GetAsync("/Gate")).StatusCode.Should().Be(HttpStatusCode.OK);

        await team.PostAsync("/Tickets/Admin/Gate/SetPassword", ("password", "Second-gate-pass-2"));

        (await terminal.GetAsync("/Gate")).StatusCode.Should().Be(HttpStatusCode.Redirect);
        using var again = await SignInTerminalAsync("Second-gate-pass-2");
        (await again.GetAsync("/Gate")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [HumansFact]
    public async Task TicketCode_FromMail_OpensWithoutSignIn()
    {
        var settingsId = await OpenSalesAsync();
        var ticket = await AdultTicketAsync(await BuyAsync(await Money.CreateMemberAsync("Ana"), settingsId));
        var mail = (await MailsAsync("ticket_issued")).Single();

        var image = await Client.GetAsync(new Uri(CodeImage().Match(mail.HtmlBody).Groups["url"].Value).PathAndQuery);

        (image.StatusCode, image.Content.Headers.ContentType!.MediaType).Should().Be((HttpStatusCode.OK, "image/png"));
        (await Client.GetAsync($"/Tickets/Code/{ticket.Barcode}")).StatusCode.Should().Be(
            HttpStatusCode.NotFound, "only a link Humans made shows a code, never text somebody typed");
    }

    private async Task<HttpClient> SignInTerminalAsync(string password)
    {
        var http = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var page = await (await http.GetAsync("/Account/GateSignIn")).Content.ReadAsStringAsync();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["username"] = SystemUserIds.GateTerminalLoginName,
            ["password"] = password,
            ["__RequestVerificationToken"] = TestMember.TokenIn(page),
        });
        await http.PostAsync("/Account/GateSignIn", form);
        return http;
    }

    [GeneratedRegex("<img src=\"(?<url>[^\"]+/Tickets/Code/[^\"]+)\"", RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex CodeImage();
}
