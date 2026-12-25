using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Tasks.Services;
using Humans.Tasks.ViewComponents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Humans.Tasks;

/// <summary>
/// Tasks on <c>/Search</c>: the tasks the lists show by default, by title. A hidden one is never found by its title,
/// whoever searches; its id finds it only for those who may see it.
/// </summary>
internal sealed class TasksSearch : ISearchContributor
{
    IEnumerable<SearchCategory> ISearchContributor.Categories() =>
    [
        new("Task",
            sp => sp.GetRequiredService<IStringLocalizer<TasksResource>>()["Tasks_List_Title"].Value,
            "fa-solid fa-list-check", typeof(TasksSearchResultViewComponent), SearchAsync, Weight: 50),
    ];

    private static async Task<IReadOnlyList<SearchHit>> SearchAsync(
        IServiceProvider sp, string query, CancellationToken ct)
    {
        var tasks = sp.GetRequiredService<ITaskService>();
        if (Guid.TryParse(query, out var id))
        {
            return await tasks.GetTaskAsync(id, ct) is { } task
                ? [new(task.Id, task.Title, StringSearchExtensions.ExactNameScore)]
                : [];
        }

        return [.. tasks.Listed(await tasks.GetTasksAsync(ct))
            .Where(t => !t.IsEffectivelyHidden)
            .Select(t => new SearchHit(t.Id, t.Title, t.Title.NameMatchScore(query)))
            .Where(h => h.Score > 0)];
    }
}
