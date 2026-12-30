using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Settings.ViewComponents;

internal sealed class GateSettingsTabViewComponent(ISettingsService settings) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var events = (await settings.GetAllEventSettingsAsync())
            .Where(e => e.Status != EventSettingsStatus.Deleted)
            .OrderBy(e => e.GateOpeningDate)
            .ToList();
        var selected = Guid.TryParse(HttpContext.Request.Query["event"], out var id)
            ? events.Find(e => e.Id == id)
            : settings.GetActiveEventSettings();
        return View(new GateSettingsTabViewModel(events, selected ?? events.LastOrDefault()));
    }
}

internal sealed record GateSettingsTabViewModel(
    IReadOnlyList<EventSettingsInfo> Events, EventSettingsInfo? Selected);
