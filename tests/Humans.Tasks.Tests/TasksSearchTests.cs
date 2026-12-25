using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Base.Interfaces;
using Humans.Tasks.Domain;
using Humans.Tasks.Services;
using Humans.Tasks.ViewComponents;
using Microsoft.Extensions.DependencyInjection;
using static Humans.Tasks.Tests.TaskTestKit;

namespace Humans.Tasks.Tests;

/// <summary>What <c>/Search</c> finds of Tasks, over the real service, so its own visibility rules decide.</summary>
public sealed class TasksSearchTests
{
    private readonly TaskTestKit _kit = new();
    private readonly Guid _me = Guid.NewGuid();

    [HumansFact]
    public async Task Search_ListedTask_IsFoundByTitle()
    {
        var task = await _kit.CreateAsync(Input(title: "Build the shade"));
        await _kit.CreateAsync(Input(title: "Book the van"));
        _kit.SignIn(_me, manages: []);

        (await SearchAsync("shade")).Should().ContainSingle().Which.Should().Be(new SearchHit(task.Id, "Build the shade", 60));
    }

    [HumansTheory]
    [Xunit.InlineData(false)]
    [Xunit.InlineData(true)]
    public async Task Search_HiddenTask_NobodyFindsByTitle(bool admin)
    {
        var hidden = await _kit.CreateAsync(Input(title: "Build the shade", hidden: true));
        await _kit.Service.AssignAsync(hidden.Id, _me, _kit.Actor);
        _kit.SignIn(_me, manages: admin ? [Production] : [], roles: admin ? [RoleNames.Admin] : []);

        (await SearchAsync("shade")).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Search_HiddenTeamsTask_AdminDoesNotFindByTitle()
    {
        await _kit.CreateAsync(Input(HiddenTeam, title: "Build the shade"));
        _kit.SignIn(_me, manages: [], RoleNames.Admin);

        (await SearchAsync("shade")).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Search_FinishedTask_IsNotFound()
    {
        var task = await _kit.CreateAsync(Input(title: "Build the shade"));
        await _kit.SetStatusAsync(task.Id, TaskItemStatus.Done);
        _kit.SignIn(_me, manages: []);

        (await SearchAsync("shade")).Should().BeEmpty();
    }

    [HumansTheory]
    [Xunit.InlineData(false)]
    [Xunit.InlineData(true)]
    public async Task Search_HiddenTaskId_NeedsSight(bool onTheTask)
    {
        var hidden = await _kit.CreateAsync(Input(hidden: true));
        if (onTheTask)
            await _kit.Service.AssignAsync(hidden.Id, _me, _kit.Actor);
        _kit.SignIn(_me, manages: []);

        (await SearchAsync(hidden.Id.ToString())).Any().Should().Be(onTheTask);
    }

    private async Task<IReadOnlyList<SearchHit>> SearchAsync(string query)
    {
        var services = new ServiceCollection().AddSingleton<ITaskService>(_kit.Service).BuildServiceProvider();
        var category = ((ISearchContributor)new TasksSearch()).Categories().Should().ContainSingle().Subject;
        category.ResultComponent.Should().Be<TasksSearchResultViewComponent>();
        return await category.SearchAsync(services, query, CancellationToken.None);
    }
}
