using AwesomeAssertions;
using Humans.Workgroups.Data;
using Humans.Workgroups.Domain;
using Humans.Workgroups.Services;
using Humans.Workgroups.Services.Demo;
using Humans.Workgroups.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;

namespace Humans.Workgroups.Tests.Services;

public sealed class WorkgroupsDemoStoryTests : WorkgroupsTestHarness
{
    private readonly FakeDemoWorld _world = new();
    private readonly CachingWorkgroupService _register;
    private readonly WorkgroupsDemoStory _story;

    public WorkgroupsDemoStoryTests()
    {
        for (var n = 81; n <= 124; n++) SeedUser($"Demo {n}", _world.Human(n));
        var services = new ServiceCollection();
        services.AddKeyedScoped<IWorkgroupService>(CachingWorkgroupService.InnerServiceKey, (_, _) => NewService());
        _register = new CachingWorkgroupService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<CachingWorkgroupService>.Instance);
        _story = new WorkgroupsDemoStory(
            new WorkgroupSeeding(new WorkgroupRepository(DbFactory), _register, AuditLog, Clock), Users, FixedOrgTimeZone.Madrid, Clock);
    }

    private Instant Now => Clock.GetCurrentInstant();

    [HumansFact]
    public async Task TellAsync_ToldTwice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await _register.GetRegisterAsync();
        _world.Created.Clear();
        _register.Clear();

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().BeEmpty();
        (await _register.GetRegisterAsync()).Should().BeEquivalentTo(before);
    }

    [HumansFact]
    public async Task TellAsync_RegisterAlreadyRead_ShowsTheNewGroups()
    {
        (await _register.GetRegisterAsync()).Should().BeEmpty();

        await _story.TellAsync(_world, CancellationToken.None);

        (await _register.GetRegisterAsync()).Should().NotBeEmpty();
    }

    [HumansFact]
    public async Task TellAsync_Telling_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var groups = await _register.GetRegisterAsync();
        groups.Select(g => g.Status).Distinct().Should().BeEquivalentTo(Enum.GetValues<WorkgroupStatus>());
        groups.Select(g => g.DormantReason).OfType<WorkgroupDormantReason>().Distinct()
            .Should().BeEquivalentTo(Enum.GetValues<WorkgroupDormantReason>());
        groups.Should().Contain(g => g.IsRegistrationOverdue(Now))
            .And.Contain(g => g.Status == WorkgroupStatus.Applied && !g.IsRegistrationOverdue(Now))
            .And.Contain(g => g.IsUpdateDue(Now))
            .And.Contain(g => g.IsOpenForComment(Now))
            .And.Contain(g => g.HasOverdueDisposition(Now))
            .And.Contain(g => g.IsSensitive && g.NextMeeting(Now) != null)
            .And.Contain(g => g.Status == WorkgroupStatus.Active && !g.Coordinators().Any())
            .And.Contain(g => g.HasBudget && g.PendingMembers().Any());
        var documents = groups.SelectMany(g => g.Documents).ToList();
        documents.Select(d => d.Status).Distinct().Should().BeEquivalentTo(Enum.GetValues<WorkgroupDocumentStatus>());
        documents.Select(d => d.Disposition).OfType<WorkgroupDisposition>().Distinct()
            .Should().BeEquivalentTo(Enum.GetValues<WorkgroupDisposition>());
        var comments = documents.SelectMany(d => d.Comments).ToList();
        comments.Select(c => c.Disposition).Distinct().Should().BeEquivalentTo(Enum.GetValues<WorkgroupCommentDisposition>());
        comments.Should().Contain(c => c.HiddenAt != null);
    }

    // The rows skip the commands that enforce these rules, so the story must keep them itself.
    [HumansFact]
    public async Task TellAsync_Groups_KeepTheRegisterRules()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var groups = await _register.GetRegisterAsync();
        groups.Select(g => g.Slug).Should().OnlyHaveUniqueItems();
        groups.Should().OnlyContain(g => g.Coordinators().Count() <= 2)
            .And.OnlyContain(g => g.Status == WorkgroupStatus.Active || !g.PendingMembers().Any())
            .And.OnlyContain(g => !string.IsNullOrEmpty(g.Reasons)
                || (g.Status != WorkgroupStatus.Refused && g.Status != WorkgroupStatus.Withdrawn && g.DormantReason != WorkgroupDormantReason.Quiet));
        var documents = groups.SelectMany(g => g.Documents).ToList();
        documents.Should().OnlyContain(d => d.Disposition == null
            || (d.Status == WorkgroupDocumentStatus.Delivered && !string.IsNullOrEmpty(d.DispositionNote)));
        documents.SelectMany(d => d.Comments.Select(c => (Document: d, Comment: c))).Should().OnlyContain(x =>
            x.Document.CommentCategories.Contains(x.Comment.Category)
            && x.Comment.CreatedAt >= x.Document.CommentsOpenAt && x.Comment.CreatedAt < x.Document.CommentsCloseAt);
    }

    // Google claims both from the register, so a host that turns its sync on would make them for real.
    [HumansFact]
    public async Task TellAsync_Groups_ClaimNothingInGoogle()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        (await _register.GetRegisterAsync()).Should().OnlyContain(g => g.DriveFolderId == null && g.GoogleGroupEmail == null);
    }

    [HumansFact]
    public async Task RetireAsync_AfterTelling_LeavesNothingOpen()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await _story.RetireAsync(_world, CancellationToken.None);

        (await _world.MadeAsync("workgroups:", CancellationToken.None)).Should().BeEmpty();
        (await _register.GetRegisterAsync()).Should().OnlyContain(g =>
            (g.Status == WorkgroupStatus.Refused || g.Status == WorkgroupStatus.Withdrawn || g.Status == WorkgroupStatus.Dormant)
            && !g.PendingMembers().Any());
    }

    [HumansFact]
    public async Task TellAsync_AddressTaken_MakesItsOwn()
    {
        await SeedWorkgroupAsync(name: "Welcome guide");

        await _story.TellAsync(_world, CancellationToken.None);

        (await _register.GetRegisterAsync()).Where(g => g.Slug.StartsWith("welcome-guide", StringComparison.Ordinal))
            .Select(g => g.Slug).Should().BeEquivalentTo("welcome-guide", "welcome-guide-2");
    }
}
