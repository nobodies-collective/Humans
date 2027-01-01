using AwesomeAssertions;
using Humans.Holded.Contracts;
using Humans.Holded.Data;
using Humans.Holded.Domain;
using Humans.Holded.Models;
using Humans.Holded.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Holded.Tests;

[Collection("HoldedMirrorSyncGates")]
public sealed class HoldedBankMovementSyncTests
{
    private static readonly Instant FixedNow = Instant.FromUtc(2026, 8, 10, 12, 0);
    private readonly IHoldedClient _client = Substitute.For<IHoldedClient>();
    private readonly Service _service;
    private readonly Repository _repo;
    private readonly CapturingLogger<Service> _logger = new();

    public HoldedBankMovementSyncTests()
    {
        var options = TestDbOptions.InMemory<HoldedDbContext>();
        var callLog = Substitute.For<IHoldedCallLog>();
        callLog.DrainAll().Returns([]);
        _repo = new Repository(new TestDbContextFactory<HoldedDbContext>(options));
        _service = new Service(_repo, _client, callLog,
            new FakeClock(FixedNow), Options.Create(new HoldedSectionOptions()), _logger, FixedOrgTimeZone.Madrid, TestTreasuryAccounts.Of(_client));
    }

    private static HoldedBankMovementDto Line(string id, int day, string status = "pending") =>
        new() { Id = id, Date = new LocalDate(2026, 8, day), Amount = -10m, Status = status };

    private void Feed(params HoldedBankMovementDto[] lines) =>
        _client.ListBankMovementsAsync(
                "t1", Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<CancellationToken>(),
                Arg.Any<IReadOnlySet<string>?>())
            .Returns([.. lines]);

    [HumansTheory]
    [InlineData(BankSyncFailure.Transient)]
    [InlineData(BankSyncFailure.Permanent)]
    [InlineData(BankSyncFailure.Fault)]
    [InlineData(BankSyncFailure.Shutdown)]
    [InlineData(BankSyncFailure.OtherCancellation)]
    public async Task Sync_Fails_KeepsOriginalException(BankSyncFailure kind)
    {
        using var request = new CancellationTokenSource();
        Exception failure = kind switch
        {
            BankSyncFailure.Transient => new HoldedTransientException("Bank feed unavailable"),
            BankSyncFailure.Permanent => new HoldedPermanentException(403, null, "Bank feed forbidden"),
            BankSyncFailure.Shutdown => new OperationCanceledException(request.Token),
            BankSyncFailure.OtherCancellation => new OperationCanceledException("Dependency canceled"),
            _ => new IOException("Bank mirror unavailable"),
        };
        async Task<IReadOnlyList<HoldedBankMovementDto>> FailAsync()
        {
            if (kind is BankSyncFailure.Shutdown) await request.CancelAsync();
            throw failure;
        }
        _client.ListBankMovementsAsync("t1", Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), request.Token,
            Arg.Any<IReadOnlySet<string>?>()).Returns(_ => FailAsync());
        var sync = () => _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 1),
            new LocalDate(2026, 8, 9), ct: request.Token);

        (await Record.ExceptionAsync(sync)).Should().BeSameAs(failure);
        var log = _logger.Entries.Should().ContainSingle().Subject;
        var expected = kind is BankSyncFailure.Transient or BankSyncFailure.Permanent or BankSyncFailure.Shutdown;
        log.Level.Should().Be(expected ? LogLevel.Warning : LogLevel.Error);
        log.Exception.Should().BeSameAs(expected ? null : failure);
        if (kind is BankSyncFailure.Transient or BankSyncFailure.Permanent) log.Message.Should().Contain(failure.Message);
    }

    [HumansFact]
    public async Task Sync_Window_ReplacesOnlyThatWindow()
    {
        Feed(Line("a", 1), Line("b", 5));
        await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 9));

        // Each sync replaces only its own window: "a" outlives the 5-9 sync and goes with the 1-4 one.
        Feed(Line("b", 5, "reconciled"));
        (await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 5), new LocalDate(2026, 8, 9)))
            .Should().BeTrue();
        Feed(Line("c", 6));
        await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 4));

        var mirror = await _service.GetBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 9));
        mirror.LastSyncAt.Should().Be(FixedNow);
        mirror.Movements.Select(m => (m.Id, m.Status)).Should().BeEquivalentTo([("b", "reconciled"), ("c", "pending")]);
    }

    [HumansFact]
    public async Task Sync_EmptyFeed_StampsOnlyOwnTreasury()
    {
        LocalDate from = new(2026, 8, 1), to = new(2026, 8, 9);
        Feed();
        (await _service.SyncBankMovementsAsync("t1", from, to)).Should().BeTrue();

        (await _service.GetBankMovementsAsync("t1", from, to)).LastSyncAt.Should().Be(FixedNow);
        (await _service.GetBankMovementsAsync("t2", from, to)).LastSyncAt.Should().BeNull();
    }

    [HumansFact]
    public async Task Sync_SeveralTreasuries_TracksEachSeparately()
    {
        LocalDate from = new(2026, 8, 1), to = new(2026, 8, 9);
        Feed(Line("a", 1), Line("b", 2));
        _client.ListBankMovementsAsync("t2", from, to, Arg.Any<CancellationToken>(), Arg.Any<IReadOnlySet<string>?>())
            .Returns<IReadOnlyList<HoldedBankMovementDto>>(_ => throw new HoldedTransientException("t2 down"));

        await _service.SyncBankMovementsAsync("t1", from, to);
        (await Record.ExceptionAsync(() => _service.SyncBankMovementsAsync("t2", from, to)))
            .Should().BeOfType<HoldedTransientException>();

        var rows = (await _service.GetSummaryAsync()).SyncStates;
        rows.Should().ContainSingle(r => r.FullName == "Bank movements · t1")
            .Which.Should().Match<HoldedSyncStateRow>(r =>
                r.Status == "Idle" && r.LastCount == 2 && r.LastError == null && r.LastSyncAt == FixedNow);
        rows.Should().ContainSingle(r => r.FullName == "Bank movements · t2")
            .Which.Should().Match<HoldedSyncStateRow>(r =>
                r.Status == "Error" && r.LastError == "t2 down" && r.LastSyncAt == null);
        (await _service.GetBankMovementsAsync("t2", from, to)).LastSyncAt.Should().BeNull();
    }

    private void StubOtherSyncs()
    {
        _client.ListPurchaseDocumentsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedPurchaseDocListItemDto>());
        _client.ListContactsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedContactDto>());
        _client.ListLedgerEntriesAsync(Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), null, Arg.Any<CancellationToken>())
            .Returns(new List<HoldedLedgerLineDto>());
        _client.ListAccountingAccountsAsync(Arg.Any<CancellationToken>()).Returns(new List<HoldedAccountDto>());
    }

    [HumansTheory]
    [InlineData(false, 2026, 6, 26)]
    [InlineData(true, 2020, 1, 1)]
    public async Task SyncNow_CopiedFeed_IsReadAgain(bool full, int year, int month, int day)
    {
        StubOtherSyncs();
        Feed(Line("a", 1), Line("b", 5));
        await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 9));
        Feed(Line("a", 1, "reconciled"), Line("b", 5));

        var result = await _service.SyncNowAsync(full);

        result.Should().BeEquivalentTo(new HoldedSyncNowResult([], AllRan: true));
        await _client.Received(1).ListBankMovementsAsync("t1", new LocalDate(year, month, day), new LocalDate(2026, 8, 10),
            Arg.Any<CancellationToken>(), Arg.Any<IReadOnlySet<string>?>());
        (await _service.GetBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 9))).Movements
            .Select(m => (m.Id, m.Status)).Should().BeEquivalentTo([("a", "reconciled"), ("b", "pending")]);
    }

    [HumansFact]
    public async Task Sync_ReconciledAmount_FollowsHolded()
    {
        var from = new LocalDate(2026, 8, 1);
        var to = new LocalDate(2026, 8, 9);
        Feed(Line("a", 3, "partial") with { ReconciledAmount = -4m });
        await _service.SyncBankMovementsAsync("t1", from, to);
        Feed(Line("a", 3, "partial") with { ReconciledAmount = -6m });

        await _service.SyncBankMovementsAsync("t1", from, to);

        (await _service.GetBankMovementsAsync("t1", from, to)).Movements
            .Should().ContainSingle().Which.ReconciledAmount.Should().Be(-6m);
    }

    [HumansFact]
    public async Task Sync_LineWithoutBalance_GetsIt()
    {
        var from = new LocalDate(2026, 8, 1);
        var to = new LocalDate(2026, 8, 9);
        Feed(Line("a", 3));
        await _service.SyncBankMovementsAsync("t1", from, to);
        Feed(Line("a", 3) with { Balance = 90m });

        await _service.SyncBankMovementsAsync("t1", from, to);

        (await _service.GetBankMovementsAsync("t1", from, to)).Movements
            .Should().ContainSingle().Which.Balance.Should().Be(90m);
    }

    [HumansFact]
    public async Task SyncNow_OldSettledLine_StartsAtOldestOpenLine()
    {
        StubOtherSyncs();
        Feed(new HoldedBankMovementDto { Id = "settled", Date = new LocalDate(2026, 3, 3), Amount = -10m, Status = "reconciled" },
            new HoldedBankMovementDto { Id = "open", Date = new LocalDate(2026, 5, 20), Amount = -10m, Status = "partial" });
        await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 3, 1), new LocalDate(2026, 8, 9));

        await _service.SyncNowAsync();

        await _client.Received(1).ListBankMovementsAsync("t1", new LocalDate(2026, 5, 20), new LocalDate(2026, 8, 10),
            Arg.Any<CancellationToken>(), Arg.Any<IReadOnlySet<string>?>());
    }

    [HumansFact]
    public async Task SyncNow_FeedFails_NamesBankMovements()
    {
        StubOtherSyncs();
        Feed();
        await _service.SyncBankMovementsAsync("t1", new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 9));
        _client.ListBankMovementsAsync("t1", Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<CancellationToken>(),
                Arg.Any<IReadOnlySet<string>?>())
            .Returns<IReadOnlyList<HoldedBankMovementDto>>(_ => throw new HoldedTransientException("feed down"));

        (await _service.SyncNowAsync()).Should().BeEquivalentTo(new HoldedSyncNowResult(["bank movements"], AllRan: false));
    }

    [HumansFact]
    public async Task Summary_BankFeeds_AreNamedByTheirAccount()
    {
        LocalDate from = new(2026, 8, 1), to = new(2026, 8, 9);
        Feed();
        await _service.SyncBankMovementsAsync("t1", from, to);
        await _service.SyncBankMovementsAsync("closed", from, to);
        await _service.SyncBankMovementsAsync("new", from, to);
        _client.IsConfigured.Returns(true);
        _client.ListTreasuryAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([
                new HoldedTreasuryAccountInfo("t1", "Sabadell", IsGateway: false, 57200001),
                new HoldedTreasuryAccountInfo("new", "Opened today", IsGateway: false, 57200009),
            ]);
        await _repo.ReplaceAccountsAsync([new HoldedAccount { Number = 57200001, HoldedId = "a1", Name = "Bancos" }], FixedNow);

        (await _service.GetSummaryAsync()).SyncStates.Select(r => (r.FullName, r.Treasury?.LedgerAccountNum))
            .Should().BeEquivalentTo([("Bank movements · Sabadell", (int?)57200001), ("Bank movements · closed", null),
                ("Bank movements · Opened today", null)]);
    }
}

public enum BankSyncFailure { Transient, Permanent, Fault, Shutdown, OtherCancellation }
