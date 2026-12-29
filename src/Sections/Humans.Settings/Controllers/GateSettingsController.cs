using Humans.Base.Authorization;
using Humans.Base.Controllers;
using Humans.Settings.Services;
using Humans.Tickets.Contracts;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NodaTime.Text;

namespace Humans.Settings.Controllers;

[Authorize(Policy = PolicyNames.ScannerAccess)]
[Authorize(Policy = TicketsPolicies.Manage)]
[Route("Gate/Admin")]
internal sealed class GateSettingsController(
    ISettingsWriteService settings, IUserService users) : HumansControllerBase(users)
{
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid eventId, string? generalEntryOpensAtUtc)
    {
        var target = $"/Settings?event={eventId}#gate";
        if (!ModelState.IsValid)
        {
            SetError("Invalid gate settings.");
            return Redirect(target);
        }

        Instant? opensAt = null;
        if (!string.IsNullOrWhiteSpace(generalEntryOpensAtUtc))
        {
            var parsed = InstantPattern.ExtendedIso.Parse(generalEntryOpensAtUtc);
            if (!parsed.Success)
            {
                SetError("Invalid date/time. Use a UTC instant like 2026-07-06T10:00:00Z.");
                return Redirect(target);
            }
            opensAt = parsed.Value;
        }

        var result = await settings.SaveGeneralEntryOpeningAsync(eventId, opensAt);
        if (result.Succeeded)
            SetSuccess("Gate settings saved.");
        else
            SetError(result.ErrorMessage!);
        return Redirect(target);
    }
}
