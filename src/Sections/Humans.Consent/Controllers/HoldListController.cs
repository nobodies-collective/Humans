using Humans.Base.Authorization;
using Humans.Base.Controllers;
using Humans.Consent.Models;
using Humans.Consent.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Consent.Controllers;

[Authorize(Policy = PolicyNames.AdminOnly)]
[Route("Consent/HoldList")]
internal sealed class HoldListController(
    IUserService userService,
    HoldListService holdList) : HumansControllerBase(userService)
{
    [HttpGet("")]
    public async Task<IActionResult> Index() =>
        View(new HoldListViewModel { Entries = await holdList.GetEntriesAsync() });

    [HttpPost("Add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(HoldListViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Entries = await holdList.GetEntriesAsync();
            return View(nameof(Index), model);
        }

        await holdList.AddAsync(model.Name, model.Note);
        SetSuccess("Name added to the hold list.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/Remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid id)
    {
        if (await holdList.RemoveAsync(id))
            SetSuccess("Name removed from the hold list.");
        else
            SetError("That name is no longer on the hold list.");
        return RedirectToAction(nameof(Index));
    }
}
