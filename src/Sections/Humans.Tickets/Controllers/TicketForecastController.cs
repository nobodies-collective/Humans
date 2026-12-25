using Humans.Tickets.Services.Forecast;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Tickets.Controllers;

/// <summary>The attendance forecast shared with other organisers: anyone with the link sees it, and nothing leads to it.</summary>
[Route("Tickets/Forecast")]
internal sealed class TicketForecastController(TicketForecastService forecasts) : Controller
{
    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Index(Guid id)
    {
        Response.Headers["X-Robots-Tag"] = "noindex";
        return await forecasts.GetByLinkAsync(id) is { } history
            ? View("~/Views/Tickets/Forecast/Index.cshtml", history)
            : NotFound();
    }
}
