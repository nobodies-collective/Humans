using AwesomeAssertions;
using Humans.Holded.Contracts;
using Humans.Holded.Data;
using Humans.Holded.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Holded.Tests.Services;

// Mirror sync gates are process-wide, so classes exercising real syncs must run serially.
[Collection("HoldedMirrorSyncGates")]
public sealed class CachingHoldedServiceTests
{
    private const int Account = 62900001;
    private static readonly Instant FixedNow = Instant.FromUtc(2026, 8, 10, 12, 0);

    private readonly IHoldedClient _client = Substitute.For<IHoldedClient>();
    private readonly CachingHoldedService _service;

    public CachingHoldedServiceTests()
    {
        var callLog = Substitute.For<IHoldedCallLog>();
        callLog.DrainAll().Returns([]);
        _client.ListAccountingAccountsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedAccountDto>());
        _client.ListPurchaseDocumentsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedPurchaseDocListItemDto>());
        _client.ListContactsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedContactDto>());

        var inner = new Service(
            new Repository(new TestDbContextFactory<HoldedDbContext>(TestDbOptions.InMemory<HoldedDbContext>())),
            _client, callLog, new FakeClock(FixedNow), Options.Create(new HoldedSectionOptions()),
            NullLogger<Service>.Instance, FixedOrgTimeZone.Madrid, TestTreasuryAccounts.Of(_client));

        var services = new ServiceCollection();
        services.AddKeyedScoped<IHoldedService>(CachingHoldedService.InnerServiceKey, (_, _) => inner);
        services.AddKeyedScoped<IHoldedAdminService>(CachingHoldedService.InnerServiceKey, (_, _) => inner);
        _service = new CachingHoldedService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CachingHoldedService>.Instance);
    }

    private void HoldedReturns(params decimal[] debits) =>
        _client.ListLedgerEntriesAsync(Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns([.. debits.Select((debit, i) => new HoldedLedgerLineDto
            {
                EntryId = $"e{i}",
                EntryNumber = i + 1,
                Line = 1,
                AccountNum = Account,
                Date = FixedNow - Duration.FromDays(1),
                Debit = debit,
                Credit = 0m,
            })]);

    [HumansFact]
    public async Task GetLedgerLines_SecondRead_ServedFromMemory()
    {
        HoldedReturns(10m);
        await _service.SyncLedgerAsync();

        var first = await _service.GetLedgerLinesAsync(Account);
        var second = await _service.GetLedgerLinesAsync(Account);

        second.Should().BeSameAs(first);
        _service.Hits.Should().Be(1);
    }

    public enum SyncPath { Ledger, OneAccount, Everything }

    [HumansTheory]
    [InlineData(SyncPath.Ledger)]
    [InlineData(SyncPath.OneAccount)]
    [InlineData(SyncPath.Everything)]
    public async Task GetLedgerLines_AfterLedgerSync_ShowsNewLines(SyncPath path)
    {
        HoldedReturns(10m);
        await _service.SyncLedgerAsync();
        (await _service.GetLedgerLinesAsync(Account)).Should().ContainSingle();

        HoldedReturns(10m, 25m);
        _ = path switch
        {
            SyncPath.Ledger => await _service.SyncLedgerAsync(),
            SyncPath.OneAccount => await _service.SyncAccountLedgerAsync(Account),
            _ => (await _service.SyncNowAsync()).AllRan,
        };

        (await _service.GetLedgerLinesAsync(Account)).Select(l => l.Debit).Should().BeEquivalentTo([10m, 25m]);
        (await _service.GetAccountBalancesAsync())[Account].Should().Be(35m);
    }

    [HumansFact]
    public async Task GetContacts_AfterContactSync_ShowsNewContacts()
    {
        (await _service.GetContactsAsync()).Contacts.Should().BeEmpty();

        _client.ListContactsAsync(Arg.Any<CancellationToken>())
            .Returns(new List<HoldedContactDto> { new() { Id = "c1", Name = "Vendor" } });
        await _service.SyncContactsAsync();

        var mirror = await _service.GetContactsAsync();
        mirror.Contacts.Should().ContainSingle(c => c.Id == "c1");
        mirror.LastSyncAt.Should().Be(FixedNow);
    }

    [HumansFact]
    public async Task GetPurchaseDocuments_AfterPurchaseSync_ShowsNewDocuments()
    {
        (await _service.GetPurchaseDocumentsAsync()).Docs.Should().BeEmpty();

        _client.ListPurchaseDocumentsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedPurchaseDocListItemDto>
        {
            new() { Id = "d1", DocNumber = "D1", ContactName = "Vendor", Date = FixedNow, Subtotal = 100m, Tax = 21m, Total = 121m },
        });
        _client.GetPurchaseDocumentAsync("d1", Arg.Any<CancellationToken>())
            .Returns(new HoldedPurchaseDocumentDto { Notes = "first" });
        await _service.SyncPurchaseDocumentsAsync();
        (await _service.GetPurchaseDocumentsAsync()).Docs.Should().ContainSingle(d => d.Notes == "first");

        _client.GetPurchaseDocumentAsync("d1", Arg.Any<CancellationToken>())
            .Returns(new HoldedPurchaseDocumentDto { Notes = "second" });
        await _service.SyncPurchaseDocumentNotesAsync(["d1"]);

        (await _service.GetPurchaseDocumentsAsync()).Docs.Should().ContainSingle(d => d.Notes == "second");
    }

    [HumansFact]
    public async Task GetChart_AfterChartSync_ShowsNewAccounts()
    {
        (await _service.GetChartAsync()).Should().BeEmpty();

        _client.ListAccountingAccountsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedAccountDto>
        {
            new() { Id = "a1", Number = Account, Name = "Other services", Debit = 0m, Credit = 0m, Balance = 0m },
        });
        await _service.SyncChartAsync();

        (await _service.GetChartAsync()).Should().ContainSingle(a => a.Number == Account);
    }
}
