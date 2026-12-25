using Humans.Base.Controllers;
using Humans.Teams.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Teams.Controllers;

/// <summary><see cref="IVolunteerNoteService"/> decides who may write a note.</summary>
[Authorize]
[Route("Teams")]
internal sealed class VolunteerNoteController(
    IUserService userService,
    IVolunteerNoteService notes) : HumansControllerBase(userService)
{
    [HttpPost("{teamId:guid}/Notes/{id:guid}/Add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid teamId, Guid id, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            await notes.AddAsync(teamId, id, text);
        return RedirectToAction("ViewProfile", "ProfileView", new { id }, $"notes-{teamId}");
    }
}
