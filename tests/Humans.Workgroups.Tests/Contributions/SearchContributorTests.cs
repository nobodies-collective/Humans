using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Workgroups.Domain;
using Humans.Workgroups.Services;
using Humans.Workgroups.ViewComponents;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;

namespace Humans.Workgroups.Tests.Contributions;

public sealed class SearchContributorTests
{
    private readonly IWorkgroupService _workgroups = Substitute.For<IWorkgroupService>();

    [HumansFact]
    public async Task Search_RegisterEntry_IsFoundByName()
    {
        var group = Group("Water policy");
        _workgroups.GetRegisterAsync(Arg.Any<CancellationToken>()).Returns([group, Group("Statutes")]);

        (await SearchAsync("water")).Should().Equal(new SearchHit(group.Id, "Water policy", 80));
    }

    /// <summary>Everybody may read a sensitive group's name, but not its documents.</summary>
    [HumansFact]
    public async Task Search_SensitiveContent_IsNotFound()
    {
        var group = Group("Conduct") with
        {
            IsSensitive = true,
            Documents = [Document("Harassment report")],
        };
        _workgroups.GetRegisterAsync(Arg.Any<CancellationToken>()).Returns([group]);

        (await SearchAsync("harassment")).Should().BeEmpty();
        (await SearchAsync("conduct")).Should().ContainSingle();
    }

    private async Task<IReadOnlyList<SearchHit>> SearchAsync(string query)
    {
        var services = new ServiceCollection().AddSingleton(_workgroups).BuildServiceProvider();
        var category = ((ISearchContributor)new Section()).Categories().Should().ContainSingle().Subject;
        category.ResultComponent.Should().Be<WorkgroupsSearchResultViewComponent>();
        return await category.SearchAsync(services, query, CancellationToken.None);
    }

    private static readonly Instant Joined = Instant.FromUtc(2027, 1, 1, 0, 0);

    private static WorkgroupInfo Group(string name) => new(Guid.NewGuid(), "group", name, "Purpose", "Report",
        WorkgroupDeliverableKind.Report, WorkgroupAudience.Board, null, WorkgroupStatus.Active,
        null, null, null, null, Joined, Joined, null, [], [], [], [], null, null, null);

    private static WorkgroupDocumentInfo Document(string title) => new(Guid.NewGuid(), title,
        WorkgroupDocumentKind.Deliverable, "Body", WorkgroupDocumentStatus.Published, [],
        null, null, null, null, null, null, null, Joined, Joined, []);
}
