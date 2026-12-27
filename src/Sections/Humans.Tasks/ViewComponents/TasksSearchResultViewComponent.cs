using Microsoft.AspNetCore.Mvc;

namespace Humans.Tasks.ViewComponents;

/// <summary>Draws the row from the hit alone: tasks are not cached, so fetching each one would load them all per row.</summary>
internal sealed class TasksSearchResultViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(Guid key, string sortKey) => View(new TasksSearchResultViewModel(key, sortKey));
}

internal sealed record TasksSearchResultViewModel(Guid Id, string Title);
