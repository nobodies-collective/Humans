using AwesomeAssertions;
using Humans.Finance.Contracts;
using Humans.Preapprovals.Contracts;
using Humans.Preapprovals.Data;
using Humans.Preapprovals.Domain;
using Humans.Preapprovals.Services;
using Humans.Preapprovals.Services.Demo;
using Humans.Preapprovals.Tests.Infrastructure;
using NSubstitute;

namespace Humans.Preapprovals.Tests.Services;

public sealed class PreapprovalsDemoStoryTests : PreapprovalsTestHarness
{
    private const string AccountKey = "finance:account:62999001";
    private const string HeldKey = PreapprovalsDemoStory.GrantKeyPrefix + PreapprovalsDemoStory.RevokedWhileHeld;

    private readonly FakeDemoWorld _world = new();
    private readonly PreapprovalRepository _repository;
    private readonly PreapprovalSeeding _seeding;
    private readonly PreapprovalsDemoStory _story;

    public PreapprovalsDemoStoryTests()
    {
        _repository = new PreapprovalRepository(DbFactory);
        _seeding = new PreapprovalSeeding(_repository, AuditLog, Clock);
        _story = new PreapprovalsDemoStory(_seeding, Finance, FixedOrgTimeZone.Madrid, Clock);
        Finance.ListExpenseAccountsAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(
        [
            new ExpenseAccountOption(62900150, "acc-62900150", "A real account", false, true),
            new ExpenseAccountOption(62999001, "demo-account-62999001", "Low income travel support", false, true),
        ]);
        _world.Add(AccountKey, Guid.NewGuid());
    }

    [HumansFact]
    public async Task TellAsync_NoDemoAccount_MakesNothing()
    {
        await _world.MarkRetiredAsync(AccountKey, CancellationToken.None);

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().BeEmpty();
        _world.Lines.Should().ContainSingle(line => line.Contains("no programs", StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task TellAsync_ToldTwice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await ProgramsAsync();
        _world.Created.Clear();

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().BeEmpty();
        (await ProgramsAsync()).Should().BeEquivalentTo(before);
    }

    // The rows skip the commands that enforce these rules, so the story must keep them itself.
    [HumansFact]
    public async Task TellAsync_Grants_KeepTheProgramRules()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var programs = await ProgramsAsync();
        programs.Should().OnlyContain(p => p.HoldedAccountNumber == 62999001)
            .And.OnlyContain(p => p.Remaining == null || p.Remaining >= 0)
            .And.OnlyContain(p => p.Kind == ProgramKind.PerGrantAmount || p.Grants.All(g => g.MaxAmount == p.PerPersonAmount))
            .And.OnlyContain(p => p.Grants.Where(g => g.Status == GrantStatus.Applied)
                .GroupBy(g => g.BeneficiaryUserId).All(mine => mine.Count() == 1));
        programs.SelectMany(p => p.Grants).Should().OnlyContain(g => g.MaxAmount > 0 && g.CreatedAt <= g.UpdatedAt);
    }

    [HumansFact]
    public async Task TellAsync_Telling_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var programs = await ProgramsAsync();
        programs.Should().Contain(p => p.IsAcceptingApplications(Today) && p.Kind == ProgramKind.FixedPerPerson)
            .And.Contain(p => p.IsAcceptingApplications(Today) && p.Kind == ProgramKind.PerGrantAmount)
            .And.Contain(p => p.Status == ProgramStatus.Closed)
            .And.Contain(p => p.DeadlinePassed(Today) && p.OpenApplications > 0 && p.NotClaimed(Today) > 0)
            .And.Contain(p => p.TotalCeiling == null && p.ManagerUserIds.Count == 0 && p.Grants.Count == 0);
        // A claimed grant comes from Expenses' story, which files the claim.
        programs.SelectMany(p => p.Grants).Select(g => g.Status).Distinct()
            .Should().BeEquivalentTo(Enum.GetValues<GrantStatus>().Except([GrantStatus.Claimed]));
    }

    [HumansFact]
    public async Task HeldStory_GrantClaimed_RevokesItOnce()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var grant = (await HeldGrantAsync())!;
        var reportId = Guid.NewGuid();
        grant.Status = GrantStatus.Claimed;
        grant.ExpenseReportId = reportId;
        await _repository.UpdateGrantAsync(grant);
        var held = new HeldPreapprovalDemoStory(_seeding);

        await held.TellAsync(_world, CancellationToken.None);
        AuditLog.ClearReceivedCalls();
        await held.TellAsync(_world, CancellationToken.None);

        (await HeldGrantAsync()).Should().Match<PreapprovalGrant>(g => g.Status == GrantStatus.Revoked && g.ExpenseReportId == reportId);
        AuditLog.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task HeldStory_GrantNotClaimed_LeavesItOpen()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await new HeldPreapprovalDemoStory(_seeding).TellAsync(_world, CancellationToken.None);

        (await HeldGrantAsync())!.Status.Should().Be(GrantStatus.Open);
    }

    [HumansFact]
    public async Task RetireAsync_AfterTelling_LeavesNothingOpen()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await _story.RetireAsync(_world, CancellationToken.None);

        (await _world.MadeAsync("preapprovals:", CancellationToken.None)).Should().BeEmpty();
        var programs = await ProgramsAsync();
        programs.Should().OnlyContain(p => p.Status == ProgramStatus.Closed);
        programs.SelectMany(p => p.Grants).Should().OnlyContain(g => g.IsTerminal);
    }

    private async Task<PreapprovalGrant?> HeldGrantAsync() =>
        await _repository.GetGrantAsync((await _world.MadeAsync(HeldKey, CancellationToken.None))[HeldKey]);

    private Task<IReadOnlyList<ProgramInfo>> ProgramsAsync() => NewService().GetProgramsAsync();
}
