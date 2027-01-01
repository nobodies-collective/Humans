using Humans.Base.Controllers;
using Humans.Calendar.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Calendar.Controllers;

/// <summary>The favourite heart's endpoints: the same shape as the event guide's, which <c>site.js</c> drives.</summary>
[ApiController]
[Authorize]
[Route("api/calendar/favourites")]
internal sealed class CalendarFavouritesApiController(
    CalendarFavouriteService favourites,
    IUserService users,
    ILogger<CalendarFavouritesApiController> logger) : ApiControllerBase(users)
{
    [HttpGet("")]
    public async Task<IActionResult> Get()
    {
        if (GetCurrentUserId() is not { } userId) return Unauthorized();
        return Ok((await favourites.GetEventIdsAsync(userId)).Select(id => new { id }));
    }

    [HttpPost("{eventId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid eventId)
    {
        if (await favourites.AddAsync(eventId)) return Ok(new { favourited = true });
        logger.LogWarning("Rejected favourite: calendar event {EventId} not found", eventId);
        return NotFound();
    }

    [HttpDelete("{eventId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid eventId) =>
        await favourites.RemoveAsync(eventId) ? Ok(new { unfavourited = true }) : NotFound();
}
