using Humans.Teams.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Teams.ViewComponents;

internal sealed class VolunteerNotesViewComponent(IVolunteerNoteService notes) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid userId)
    {
        var panels = await notes.GetPanelsAsync(userId, HttpContext.RequestAborted);
        return panels.Count == 0
            ? Content(string.Empty)
            : View(new VolunteerNotesViewModel(userId, panels));
    }
}

internal sealed record VolunteerNotesViewModel(Guid UserId, IReadOnlyList<VolunteerNotePanel> Panels);
