using Humans.Base.Authorization;
using Humans.Base.Controllers;
using Humans.Users.Models;
using Humans.Users.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Users.Controllers;

/// <summary>Legal name changes humans asked for, and names a reviewer asked them to fix.</summary>
[Authorize(Policy = PolicyNames.ConsentAdminBoardOrAdmin)]
[Route("Users/Admin/LegalNames")]
internal sealed class UsersAdminLegalNamesController(
    IUserManagement userService,
    LegalNameService legalNames) : HumansControllerBase(userService)
{
    private const string StaleMessage = "That name has changed or was already handled. Check the list again.";
    private readonly IUserManagement _userService = userService;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var reviews = await legalNames.GetReviewsAsync();
        var people = await _userService.GetUserInfosAsync([.. reviews.Select(r => r.UserId)]);
        return View(new LegalNamesViewModel([.. reviews
            .Where(r => people.ContainsKey(r.UserId))
            .Select(r => new LegalNameRow(r, people[r.UserId].FullName,
                LegalNameService.NeedsReviewer(r, people[r.UserId])))
            .OrderByDescending(r => r.NeedsReviewer)
            .ThenBy(r => r.Review.CreatedAt)]));
    }

    [HttpPost("{reviewId:guid}/Approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid reviewId, string? shownName)
    {
        if (await legalNames.ApproveAsync(reviewId, shownName))
            SetSuccess("Name approved and locked.");
        else
            SetError(StaleMessage);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{reviewId:guid}/Decline")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(Guid reviewId)
    {
        if (await legalNames.DeclineAsync(reviewId))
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
            SetSuccess("Asked them to fix their legal name. The name is unlocked until someone accepts it.");
        else
            SetInfo("They were already asked, or have no legal name to fix.");
        return RedirectToAction("Detail", "ConsentReviewQueue", new { userId });
    }
}
