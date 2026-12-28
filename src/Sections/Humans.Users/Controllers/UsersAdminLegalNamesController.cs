using Humans.Base.Authorization;
using Humans.Base.Controllers;
using Humans.Users.Contracts;
using Humans.Users.Models;
using Humans.Users.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Users.Controllers;

/// <summary>Legal name changes waiting for approval, and the button that asks someone to fix theirs.</summary>
[Authorize(Policy = PolicyNames.ConsentAdminBoardOrAdmin)]
[Route("Users/Admin/LegalNames")]
internal sealed class UsersAdminLegalNamesController(
    IUserService userService,
    LegalNameService legalNames) : HumansControllerBase(userService)
{
    private const string StaleMessage = "That request was replaced or already handled. Check the list again.";
    private readonly IUserService _userService = userService;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var requests = await legalNames.GetRequestsAsync();
        var people = await _userService.GetUserInfosAsync([.. requests.Select(r => r.UserId)]);
        return View(new LegalNamesViewModel([.. requests
            .Where(r => people.ContainsKey(r.UserId))
            .Select(r => new LegalNameRow(r, people[r.UserId].FullName))
            .OrderBy(r => r.Request.CreatedAt)]));
    }

    [HttpPost("{requestId:guid}/Approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid requestId)
    {
        if (await legalNames.ApproveAsync(requestId))
            SetSuccess("Name change approved.");
        else
            SetError(StaleMessage);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{requestId:guid}/Decline")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(Guid requestId)
    {
        if (await legalNames.DeclineAsync(requestId))
            SetSuccess("Name change declined. The name stays as it was.");
        else
            SetError(StaleMessage);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("AskForFix/{userId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AskForFix(Guid userId)
    {
        if (await legalNames.AskForFixAsync(userId))
            SetSuccess("Asked them to fix their legal name.");
        else
            SetInfo("They have no legal name to fix.");
        return RedirectToAction("Detail", "ConsentReviewQueue", new { userId });
    }
}
