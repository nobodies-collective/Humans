using Humans.Settings.Contracts;
using Humans.Gate.Models;
using Humans.Gate.Services;
using Humans.Base.Controllers;
using Humans.Users.Contracts;
using Humans.Base.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NodaTime.Text;

namespace Humans.Gate.Controllers;

/// <summary>
/// Reads need <see cref="PolicyNames.ScannerAccess"/>; the Decision write needs <see cref="PolicyNames.GateAdmit"/>, so
/// admission never rides on the read-only Scanner gate. Scans are attributed from the principal, never the request.
/// </summary>
[Authorize(Policy = PolicyNames.ScannerAccess)]
[Route("Gate")]
internal sealed class GateController(
    IGateService gate,
    IUserService users,
    IClock clock,
    ISettingsService settings,
    ILogger<GateController> logger) : HumansControllerBase(users)
{
    [HttpGet("")]
    public IActionResult Index()
    {
        var asOf = InstantPattern.ExtendedIso.Format(clock.GetCurrentInstant());
        return View(new GateIndexViewModel(asOf, settings.GetActiveEventSettings()?.GeneralEntryOpensAt is not null));
    }

    [HttpGet("Evaluate")]
    public async Task<IActionResult> Evaluate(string barcode)
    {
        var result = await gate.EvaluateAsync(barcode);
        return PartialView("_VerdictCard", GateScanCardViewModel.FromEvaluation(result));
    }

    [HttpPost("Decision")]
    [Authorize(Policy = PolicyNames.GateAdmit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decision(
        string barcode, bool? idConfirmed, bool childWithAdult, bool overrideEarly,
        string? supervisorPin, string? laneId)
    {
        if (!ModelState.IsValid || idConfirmed is not { } confirmed)
        {
            var problem = ModelState.IsValid
                ? "no idConfirmed value"
                : "malformed " + string.Join(", ", ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key));
            logger.LogWarning("Rejected gate decision from scanner {ScannerId}: {Problem}", CurrentUserId, problem);
            return BadRequest();
        }

        var decision = await gate.RecordDecisionAsync(
            new GateDecisionInput(barcode, confirmed, childWithAdult, laneId,
                ClientScanAt: null, OverrideEarly: overrideEarly, SupervisorPin: supervisorPin));

        if (decision.InputTooLong) return BadRequest();

        return PartialView("_VerdictCard", GateScanCardViewModel.FromDecision(decision, barcode, childWithAdult));
    }

    [HttpGet("Find")]
    public async Task<IActionResult> Find(string? q)
    {
        var matches = (await gate.FindTicketsByNameAsync(q))
            .OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return PartialView("_FindResults", new GateFindResultsViewModel(q?.Trim() ?? string.Empty, matches));
    }

    [HttpPost("Undo")]
    [Authorize(Policy = PolicyNames.GateAdmit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Undo(string barcode, string? supervisorPin)
    {
        var result = await gate.UndoAdmitAtGateAsync(barcode, supervisorPin);
        return PartialView("_VerdictCard", GateScanCardViewModel.FromUndo(result, barcode));
    }

}
