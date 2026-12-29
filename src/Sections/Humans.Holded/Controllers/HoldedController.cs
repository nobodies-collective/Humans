using Humans.Finance.Contracts;
using Humans.Holded.Contracts;
using Humans.Holded.Models;
using Humans.Holded.Services;
using Humans.Base.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Humans.Users.Contracts;

namespace Humans.Holded.Controllers;

[Authorize(Policy = FinancePolicies.Read)]
[Route("Holded")]
internal sealed class HoldedController(
    IUserService userService,
    IHoldedAdminService admin,
    IHoldedService holded) : HumansControllerBase(userService)
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var summary = await admin.GetSummaryAsync();
        return View(summary with { SyncStates = [.. summary.SyncStates.OrderBy(s => s.FullName, StringComparer.Ordinal)] });
    }

    [HttpGet("Accounts")]
    public async Task<IActionResult> Accounts(
        bool archived = false, bool empty = false, bool mismatched = false)
    {
        var page = await admin.GetAccountsPageAsync(new HoldedAccountsFilter(archived, empty, mismatched));
        return View(page with
        {
            Groups = [.. page.Groups.OrderBy(group => group.Digit)
                .Select(group => group with
                {
                    Accounts = [.. group.Accounts.OrderBy(account => account.Number)],
                    Subgroups = [.. group.Subgroups.OrderBy(sub => sub.Number).Select(sub => sub with { Accounts = [.. sub.Accounts.OrderBy(account => account.Number)] })],
                })],
        });
    }

    [HttpGet("Purchases")]
    public async Task<IActionResult> Purchases()
    {
        var mirror = await holded.GetPurchaseDocumentsAsync();
        return View(new HoldedPurchasesPage(
            mirror.LastSyncAt,
            [.. mirror.Docs.OrderByDescending(d => d.Date).ThenBy(d => d.DocNumber, StringComparer.Ordinal)],
            await admin.GetAccountsByIdAsync()));
    }

    [HttpGet("Calls")]
    public async Task<IActionResult> Calls() =>
        View((await admin.GetCallsByMonthAsync()).OrderBy(m => m.Year).ThenBy(m => m.Month).ToList());

    /// <summary>Any account in the chart. Figures are in the association's point of view (+ money in, − money
    /// out), not Holded's raw debit/credit sign.</summary>
    [HttpGet("Accounts/{number:int}")]
    public async Task<IActionResult> Account(int number)
    {
        var statement = await admin.GetAccountStatementAsync(number);
        if (statement is null) return NotFound();
        return View(statement);
    }

    [HttpGet("Entries/{number:int}")]
    public async Task<IActionResult> Entry(int number)
    {
        var entry = await admin.GetEntryViewAsync(number);
        if (entry is null) return NotFound();
        return View(entry);
    }

    [HttpPost("SyncNow")]
    [Authorize(Policy = FinancePolicies.Manage)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SyncNow() =>
        SyncAsync(full: false, "Synced the purchase documents, contacts, recent ledger and bank movements.");

    private async Task<IActionResult> SyncAsync(bool full, string done)
    {
        var result = await admin.SyncNowAsync(full);
        if (result.Failed.Count > 0)
            SetError($"Sync failed: {string.Join(" and ", result.Failed)}.");
        else if (result.AllRan)
            SetSuccess(done);
        else
            SetInfo("A sync was already running, so part of this one was skipped.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("RefreshUsage")]
    [Authorize(Policy = FinancePolicies.Manage)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RefreshUsage()
    {
        if (await admin.RefreshUsageAsync())
            SetSuccess("Usage refreshed.");
        else
            SetError("Holded did not answer the usage lookup; the last reading stays.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("FullSync")]
    [Authorize(Policy = FinancePolicies.Manage)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> FullSync() =>
        SyncAsync(full: true, "Full resync complete: purchase documents, contacts, the whole ledger and every bank movement.");
}
