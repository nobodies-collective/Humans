using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Caching;
using Humans.Base.Helpers;
using Humans.Budget.Contracts;
using Humans.Email.Contracts;
using Humans.Expenses.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Services;
using Humans.Finance.Services.Demo;
using Humans.Holded.Contracts;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Finance.Tests;

public class FinanceDemoStoryTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 20, 12, 0);

    private readonly TestDbContextFactory<FinanceDbContext> _factory = new(TestDbOptions.InMemory<FinanceDbContext>());
    private readonly IHoldedService _holded = TestContacts.Holded();
    private readonly IHoldedWrite _holdedWrite = Substitute.For<IHoldedWrite>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly IBudgetService _budget = Substitute.For<IBudgetService>();
    private readonly FakeDemoWorld _world = new();
    private readonly FinanceDemoStory _story;

    public FinanceDemoStoryTests()
    {
        _holded.IsConfigured.Returns(false);
        _holded.GetChartAsync(Arg.Any<CancellationToken>()).Returns([]);
        _budget.GetActiveYearAsync(Arg.Any<CancellationToken>()).Returns(new BudgetYearDetail(
            Guid.NewGuid(), "2027", "2027", BudgetYearStatus.Active, false,
            [
                new BudgetGroupDetail(Guid.NewGuid(), Guid.NewGuid(), "Departments", 0, false, true, false, null,
                    [Category("Food"), Category("Power"), Category("Tools"), Category("Water")]),
            ]));

        var users = Substitute.For<IUserService>();
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => UserFixtures.MakeUserInfo(call.Arg<Guid>()));
        users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<IEnumerable<Guid>>().ToDictionary(
                id => id, id => UserFixtures.MakeUserInfo(id) with { FirstName = "Demo", LastName = "Payee" }));

        var clock = new FakeClock(Now);
        var audit = Substitute.For<IAuditLogService>();
        var caller = TestFinanceCaller.Create(new FakeCurrentUserContext());
        var repo = new Repository(_factory);
        var service = new Service(FixedOrgTimeZone.Madrid, repo, _budget, _holded, _holdedWrite,
            Substitute.For<IExpenseHoldedBookingService>(), clock, audit, Substitute.For<IAuditViewerService>(), users,
            _email, TestFinanceEmails.Create(), Options.Create(new SepaOptions()),
            new TrackedCache<string, Dictionary<string, int>>("Finance.SepaStuckBankLines", warmOnStartup: false, NullLogger<Service>.Instance),
            new PaymentDetailsService(new PaymentDetailsRepository(_factory), users, audit, caller, clock), caller,
            NullLogger<Service>.Instance);
        _story = new FinanceDemoStory(new FinanceSeeding(repo, audit, FixedOrgTimeZone.Madrid, clock),
            service, service, service, _holded, users, FixedOrgTimeZone.Madrid, clock);

        BudgetCategoryDetail Category(string name) =>
            new(Guid.NewGuid(), name, 100m, ExpenditureType.OpEx, null, 0, []);
    }

    [HumansFact]
    public async Task TellAsync_HoldedConfigured_MakesNothing()
    {
        // Holded has no test company, so a host with a key must never hold demo money.
        _holded.IsConfigured.Returns(true);

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().BeEmpty();
        await using var db = await _factory.CreateDbContextAsync();
        (await db.HoldedManagedAccounts.AnyAsync()).Should().BeFalse();
    }

    [HumansFact]
    public async Task TellAsync_ToldTwice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await SnapshotAsync();
        _world.Created.Clear();

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().BeEmpty();
        (await SnapshotAsync()).Should().BeEquivalentTo(before);
    }

    [HumansFact]
    public async Task TellAsync_NoHolded_ShowsEveryTransferState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var rows = await new Repository(_factory).GetSepaPayoutTransferRowsAsync();
        rows.Should().Contain(r => r.IsBooked && r.ReconciledAt != null && r.BookedByUserId != null)
            .And.Contain(r => r.IsBooked && r.BookedByUserId == null)
            .And.Contain(r => r.ReconcilePending && r.JournalEntryAmount == null)
            .And.Contain(r => r.ReconcilePending && r.JournalEntryAmount == 30m)
            .And.Contain(r => r.PostedButNotBooked)
            .And.Contain(r => !r.IsBooked && !r.IsWithdrawn && !r.PostedButNotBooked);
        rows.GroupBy(r => r.FileId).Should().ContainSingle(file => file.All(r => r.IsWithdrawn));
        await using var db = await _factory.CreateDbContextAsync();
        (await db.SepaPayoutTransfers.Select(t => t.Iban).ToListAsync()).Should().OnlyContain(i => IbanValidator.IsValid(i));
    }

    [HumansFact]
    public async Task TellAsync_ActiveBudgetYear_LeavesTwoCategoriesToAdd()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await using var db = await _factory.CreateDbContextAsync();
        // Two of the four categories, and the one whose category is gone.
        (await db.HoldedCategoryMap.CountAsync()).Should().Be(3);
    }

    [HumansFact]
    public async Task RetireAsync_AfterTelling_LeavesNothingOpen()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        await _story.RetireAsync(_world, CancellationToken.None);

        (await _world.MadeAsync("finance:", CancellationToken.None)).Should().BeEmpty();
        await using var db = await _factory.CreateDbContextAsync();
        (await db.HoldedManagedAccounts.AnyAsync(a => a.IsActive)).Should().BeFalse();
        (await db.ManualTodoItems.AnyAsync(i => i.DoneAt == null)).Should().BeFalse();
        (await new Repository(_factory).GetSepaPayoutTransferRowsAsync())
            .Should().OnlyContain(r => r.IsBooked || r.IsWithdrawn || r.PostedButNotBooked);
        _email.ReceivedCalls().Should().BeEmpty();
        _holdedWrite.ReceivedCalls().Should().BeEmpty();
    }

    // A reset leaves Finance's rows in place and starts a new ledger, and an account number is unique in the map.
    [HumansFact]
    public async Task TellAsync_AfterReset_MapsNoAccountTwice()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        await _story.RetireAsync(_world, CancellationToken.None);

        await _story.TellAsync(new FakeDemoWorld(), CancellationToken.None);

        await using var db = await _factory.CreateDbContextAsync();
        (await db.HoldedCategoryMap.Select(m => m.HoldedAccountNumber).ToListAsync()).Should().OnlyHaveUniqueItems();
        (await db.HoldedManagedAccounts.Select(a => a.HoldedAccountNumber).ToListAsync()).Should().OnlyHaveUniqueItems();
        (await db.HoldedManagedAccounts.CountAsync(a => a.IsActive)).Should().Be(3);
    }

    private async Task<object> SnapshotAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        return new
        {
            Accounts = await db.HoldedManagedAccounts.AsNoTracking().ToListAsync(),
            Map = await db.HoldedCategoryMap.AsNoTracking().ToListAsync(),
            Files = await db.SepaPayoutFiles.AsNoTracking().ToListAsync(),
            Transfers = await db.SepaPayoutTransfers.AsNoTracking().ToListAsync(),
            Todo = await db.ManualTodoItems.AsNoTracking().ToListAsync(),
            Days = await db.DailyAccountDifferences.AsNoTracking().ToListAsync(),
        };
    }
}
