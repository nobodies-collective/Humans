using Humans.Workgroups.Domain;
using Humans.Workgroups.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Workgroups.ViewComponents;

internal sealed class WorkgroupsSearchResultViewComponent(IWorkgroupService workgroups) : ViewComponent
{
    /// <summary>From the cached register: a row costs no query. Renders nothing when the group no longer resolves.</summary>
    public async Task<IViewComponentResult> InvokeAsync(Guid key) =>
        await workgroups.GetByIdAsync(key) is { } group
            ? View(new WorkgroupsSearchResultViewModel(group.Name, group.Slug, group.Status))
            : Content(string.Empty);
}

internal sealed record WorkgroupsSearchResultViewModel(string Name, string Slug, WorkgroupStatus Status);
