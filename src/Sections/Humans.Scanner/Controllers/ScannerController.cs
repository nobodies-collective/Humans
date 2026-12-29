using Humans.Consent.Contracts;
using Humans.EarlyEntry.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Base.Authorization;
using Humans.Scanner.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NodaTime;

namespace Humans.Scanner.Controllers;

/// <summary>Camera tools for ticket staff: a client-only barcode decoder and a read-only ticket lookup. No action writes.</summary>
[Authorize(Policy = PolicyNames.ScannerAccess)]
[Route("Scanner")]
internal sealed class ScannerController(
    ITicketService tickets,
    IEarlyEntryService earlyEntry,
    IConsentService consents,
    ISettingsService settingsService) : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View();

    [HttpGet("Barcode")]
    public IActionResult Barcode() => View();

    [HttpGet("Tickets")]
    public IActionResult Tickets() => View();

    [HttpGet("Tickets/Card")]
    public async Task<IActionResult> Card(string? barcode)
    {
        var code = barcode?.Trim() ?? string.Empty;
        if (code.Length == 0)
            return PartialView("_TicketCard", new ScannerTicketCardViewModel(false, null, null, null, null, null));

        var hit = await tickets.FindCurrentEventAttendeeByBarcodeAsync(code);

        if (hit is null)
            return PartialView("_TicketCard", new ScannerTicketCardViewModel(false, code, null, null, null, null));

        EarlyEntryRosterRow? ee = null;
        Instant? checkedInAt = null;
        IReadOnlyList<string>? pendingConsents = null;
        DateTimeZone? burnTz = null;

        if (hit.MatchedUserId is { } userId)
        {
            ee = await earlyEntry.GetForUserAsync(userId);
            pendingConsents = [.. (await consents.GetPendingDocumentNamesAsync(userId)).Order(StringComparer.Ordinal)];

            var burn = settingsService.GetActiveEventSettings();
            burnTz = burn?.TimeZone;
            if (burn is not null)
            {
                checkedInAt = (await tickets.GetParticipationsAsync(userId))
                    .FirstOrDefault(p => p.EventSettingsId == burn.Id)?.CheckedInAt;
            }
        }

        var stub = new TicketStubInfo(
            AttendeeName: hit.AttendeeName ?? "",
            AttendeeEmail: hit.AttendeeEmail,
            Status: hit.Status,
            EarlyEntryDate: ee?.EarliestEntryDate);

        return PartialView("_TicketCard", new ScannerTicketCardViewModel(
            true, code, stub, hit.TicketTypeName, hit.TransferredToName, hit.TransferredAt,
            EarlyEntrySources: ee?.Sources,
            CheckedInAt: checkedInAt,
            PendingConsents: pendingConsents,
            BurnTimeZone: burnTz));
    }
}
