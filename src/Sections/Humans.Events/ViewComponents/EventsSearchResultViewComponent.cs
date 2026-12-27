using Humans.Events.Domain;
using Humans.Events.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Events.ViewComponents;

/// <summary>No open check of its own: callers make it.</summary>
internal sealed class EventsSearchResultViewComponent(IEventManagement events) : ViewComponent
{
    /// <summary>
    /// Nothing when the event no longer resolves. The view shows an unapproved one to Events Admin and Admin only.
    /// </summary>
    public async Task<IViewComponentResult> InvokeAsync(Guid key)
    {
        // O(1) on the approved-only cache: no query, and no per-row scan either.
        if (await events.GetApprovedEventByIdAsync(key) is { } approved)
            return View(new EventsSearchResultViewModel(approved.Title, approved.CategoryName));

        return await events.GetEventForModerationAsync(key) is { } unapproved
            ? View("Unapproved", new EventsSearchResultViewModel(unapproved.Title, unapproved.CategoryName, unapproved.Status))
            : Content(string.Empty);
    }
}

internal sealed record EventsSearchResultViewModel(string Title, string CategoryName, EventStatus Status = EventStatus.Approved);
