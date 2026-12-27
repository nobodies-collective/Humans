using Humans.Events.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Events.ViewComponents;

/// <summary>
/// Public: Razor's discovery only sees public view components; an internal one ships as inert markup. No
/// open check of its own: callers make it.
/// </summary>
public sealed class EventsSearchResultViewComponent(IEventService events) : ViewComponent
{
    /// <summary>Nothing when the event no longer resolves as approved.</summary>
    public async Task<IViewComponentResult> InvokeAsync(Guid key)
    {
        // O(1) on the approved-only cache: no query, and no per-row scan either.
        var match = await events.GetApprovedEventByIdAsync(key);
        return match is null
            ? Content(string.Empty)
            : View(new EventsSearchResultViewModel(match.Title, match.CategoryName));
    }
}

internal sealed record EventsSearchResultViewModel(string Title, string CategoryName);
