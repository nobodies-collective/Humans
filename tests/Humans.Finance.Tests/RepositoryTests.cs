using System.Globalization;
using AwesomeAssertions;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace Humans.Finance.Tests;

/// <summary>
/// The repository owns every Finance table. What is pinned here is the part
/// that is not a one-line query: what a document snapshot replaces and what updates preserve.
/// </summary>
public class RepositoryTests
{
    private static readonly Instant Created = Instant.FromUtc(2026, 4, 1, 0, 0);
    private static readonly Instant Now = Instant.FromUtc(2026, 5, 1, 12, 0);

    private static (Repository Repo, IDbContextFactory<FinanceDbContext> Factory) Make()
    {
        var options = TestDbOptions.InMemory<FinanceDbContext>();
        var factory = new Factory(options);
        return (new Repository(factory), factory);
    }

    private sealed class Factory(DbContextOptions<FinanceDbContext> options)
        : IDbContextFactory<FinanceDbContext>
    {
        public FinanceDbContext CreateDbContext() => new(options);
    }

    [HumansFact]
    public async Task DeleteCreditorContact_RemovesOnlyThatMembersRow()
    {
        var (repo, factory) = Make();
        var ana = Guid.NewGuid();
        var bo = Guid.NewGuid();
        await repo.AddCreditorContactAsync(Binding(ana, "c-a"));
        await repo.AddCreditorContactAsync(Binding(bo, "c-b"));

        (await repo.DeleteCreditorContactAsync(ana))!.HoldedContactId.Should().Be("c-a");
        (await repo.DeleteCreditorContactAsync(ana)).Should().BeNull();

        await using var ctx = await factory.CreateDbContextAsync();
        (await ctx.HoldedCreditorContacts.SingleAsync()).UserId.Should().Be(bo);
    }

    [HumansFact]
    public async Task SaveSepaTransferBooking_Row_StampsBookingFields()
    {
        var (repo, _) = Make();
        var fileId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        await repo.AddSepaPayoutAsync(
            new SepaPayoutFile
            {
                Id = fileId,
                GeneratedAt = Created,
                GeneratedByUserId = actor,
                FileName = "payout.xml",
                Checksum = "abc",
                Xml = "<x/>",
            },
            [new SepaPayoutTransfer
            {
                Id = transferId, FileId = fileId, UserId = userId, SupplierAccountNum = 40000004,
                HoldedContactId = "c1",
                CreditorName = "Ana Ruiz", Iban = "ES7921000813610123456789",
                IbanMasked = "ES79****789", Amount = 30m,
            }]);

        // A run that posted and then stopped records what landed; the booking then overwrites it
        // with the full list.
        await repo.SaveSepaTransferPaymentRefsAsync(transferId, "pay-1");
        var landed = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        landed.IsBooked.Should().BeFalse();
        landed.HoldedPaymentRefs.Should().Be("pay-1");
        landed.PostedButNotBooked.Should().BeTrue();

        // Well past 512 characters: the column must hold every ref the run posted.
        var refs = string.Join(',', Enumerable.Range(1, 30).Select(i => string.Create(CultureInfo.InvariantCulture, $"68f2a7c1e5b3d4a9f0c1b2{i:D2}")));
        await repo.SaveSepaTransferBookingAsync(transferId, Now, actor, "mv-1", null, refs);

        var row = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        row.TransferId.Should().Be(transferId);
        row.FileName.Should().Be("payout.xml");
        row.BookedAt.Should().Be(Now);
        row.BookedByUserId.Should().Be(actor);
        row.HoldedBankMovementId.Should().Be("mv-1");
        row.ReconciledAt.Should().BeNull();
        row.HoldedPaymentRefs.Should().Be(refs);
        row.HoldedContactId.Should().Be("c1");
        row.IsBooked.Should().BeTrue();
        row.PostedButNotBooked.Should().BeFalse();
    }

    [HumansFact]
    public async Task MarkSepaTransferReconciled_StampsOnlyReconciledAt()
    {
        var (repo, _) = Make();
        var fileId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        await repo.AddSepaPayoutAsync(
            new SepaPayoutFile
            {
                Id = fileId,
                GeneratedAt = Created,
                GeneratedByUserId = actor,
                FileName = "payout.xml",
                Checksum = "abc",
                Xml = "<x/>",
            },
            [new SepaPayoutTransfer
            {
                Id = transferId, FileId = fileId, UserId = userId, SupplierAccountNum = 40000004,
                HoldedContactId = "c1",
                CreditorName = "Ana Ruiz", Iban = "ES7921000813610123456789",
                IbanMasked = "ES79****789", Amount = 30m,
            }]);
        await repo.SaveSepaTransferBookingAsync(transferId, Now, actor, "mv-1", null, null);

        var reconciledAt = Now.Plus(Duration.FromHours(3));
        await repo.MarkSepaTransferReconciledAsync(transferId, reconciledAt);

        var row = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        row.BookedAt.Should().Be(Now);
        row.BookedByUserId.Should().Be(actor);
        row.HoldedBankMovementId.Should().Be("mv-1");
        row.ReconciledAt.Should().Be(reconciledAt);
    }

    [HumansFact]
    public async Task GetSepaPayoutTransferRows_Rows_CarryMovementId()
    {
        var (repo, _) = Make();
        var fileId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        await repo.AddSepaPayoutAsync(
            new SepaPayoutFile
            {
                Id = fileId,
                GeneratedAt = Created,
                GeneratedByUserId = actor,
                FileName = "payout.xml",
                Checksum = "abc",
                Xml = "<x/>",
            },
            [new SepaPayoutTransfer
            {
                Id = transferId, FileId = fileId, UserId = userId, SupplierAccountNum = 40000004,
                HoldedContactId = "c1",
                CreditorName = "Ana Ruiz", Iban = "ES7921000813610123456789",
                IbanMasked = "ES79****789", Amount = 30m,
            }]);

        var unbooked = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        unbooked.HoldedBankMovementId.Should().BeNull();
        unbooked.ReconciledAt.Should().BeNull();

        var reconciledAt = Now.Plus(Duration.FromHours(1));
        await repo.SaveSepaTransferBookingAsync(transferId, Now, actor, "mv-2", reconciledAt, null);

        var booked = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        booked.HoldedBankMovementId.Should().Be("mv-2");
        booked.ReconciledAt.Should().Be(reconciledAt);
    }

    [HumansFact]
    public async Task SaveSepaTransferWithdrawn_Row_StampsWithdrawnFields()
    {
        var (repo, _) = Make();
        var fileId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        await repo.AddSepaPayoutAsync(
            new SepaPayoutFile
            {
                Id = fileId,
                GeneratedAt = Created,
                GeneratedByUserId = actor,
                FileName = "payout.xml",
                Checksum = "abc",
                Xml = "<x/>",
            },
            [new SepaPayoutTransfer
            {
                Id = transferId, FileId = fileId, UserId = userId, SupplierAccountNum = 41000060,
                HoldedContactId = "c1",
                CreditorName = "Paul Vivien", Iban = "ES7921000813610123456789",
                IbanMasked = "ES79****789", Amount = 4800m,
            }]);

        var fresh = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        fresh.IsWithdrawn.Should().BeFalse();
        fresh.WithdrawnAt.Should().BeNull();

        await repo.SaveSepaTransfersWithdrawnAsync([transferId], Now, actor);

        var row = (await repo.GetSepaPayoutTransferRowsAsync()).Should().ContainSingle().Subject;
        row.WithdrawnAt.Should().Be(Now);
        row.WithdrawnByUserId.Should().Be(actor);
        row.IsWithdrawn.Should().BeTrue();
        row.IsBooked.Should().BeFalse();
        row.BookedAt.Should().BeNull();

        var export = (await repo.GetSepaPayoutsForUserAsync(userId)).Should().ContainSingle().Subject;
        export.WithdrawnAt.Should().Be(Now);
        export.BookedAt.Should().BeNull();
    }

    [HumansFact]
    public async Task ManagedAccounts_UpsertByNumber_KeepsIdReplacesRest()
    {
        var (repo, _) = Make();
        var t0 = Instant.FromUtc(2026, 9, 1, 0, 0);
        var first = new HoldedManagedAccount
        {
            Id = Guid.NewGuid(),
            HoldedAccountNumber = 62900150,
            HoldedAccountId = "acc-1",
            Label = "Workgroups / ALM 2027",
            IsActive = true,
            CreatedAt = t0,
            UpdatedAt = t0,
        };
        await repo.UpsertManagedAccountAsync(first);

        var t1 = t0.Plus(Duration.FromDays(1));
        await repo.UpsertManagedAccountAsync(new HoldedManagedAccount
        {
            Id = Guid.NewGuid(),
            HoldedAccountNumber = 62900150,
            HoldedAccountId = "acc-1",
            Label = "Workgroups / ALM 2027",
            IsActive = false,
            CreatedAt = t1,
            UpdatedAt = t1,
        });

        var rows = await repo.GetManagedAccountsAsync();
        var row = rows.Should().ContainSingle().Which;
        row.Id.Should().Be(first.Id);
        row.CreatedAt.Should().Be(t0);
        row.UpdatedAt.Should().Be(t1);
        row.IsActive.Should().BeFalse();
    }

    [HumansFact]
    public async Task UpsertDailyAccountDifference_SameDay_OverwritesRow()
    {
        var (repo, _) = Make();
        var day = new LocalDate(2026, 12, 20);
        await repo.UpsertDailyAccountDifferenceAsync(
            new DailyAccountDifference { Date = day, Difference = 120.50m, RecordedAt = Created });

        await repo.UpsertDailyAccountDifferenceAsync(
            new DailyAccountDifference { Date = day, Difference = 80m, RecordedAt = Now });

        var row = (await repo.GetDailyAccountDifferencesAsync(2026)).Should().ContainSingle().Subject;
        row.Difference.Should().Be(80m);
        row.RecordedAt.Should().Be(Now);
    }

    [HumansFact]
    public async Task GetDailyAccountDifferences_Year_ExcludesOtherYears()
    {
        var (repo, _) = Make();
        foreach (var day in new[] { new LocalDate(2027, 1, 1), new LocalDate(2026, 12, 31), new LocalDate(2026, 1, 1), new LocalDate(2025, 12, 31) })
            await repo.UpsertDailyAccountDifferenceAsync(
                new DailyAccountDifference { Date = day, Difference = 1m, RecordedAt = Now });

        (await repo.GetDailyAccountDifferencesAsync(2026)).Select(d => d.Date)
            .Should().BeEquivalentTo([new LocalDate(2026, 1, 1), new LocalDate(2026, 12, 31)]);
    }

    [HumansFact]
    public async Task MarkManualTodoItemDone_NotOpen_ReturnsFalse()
    {
        var (repo, _) = Make();
        var id = Guid.NewGuid();
        await repo.AddManualTodoItemAsync(new ManualTodoItem { Id = id, Text = "Book the bank fees", CreatedAt = Created });

        (await repo.MarkManualTodoItemDoneAsync(id, Now)).Should().BeTrue();
        (await repo.MarkManualTodoItemDoneAsync(id, Now)).Should().BeFalse();
        (await repo.MarkManualTodoItemDoneAsync(Guid.NewGuid(), Now)).Should().BeFalse();
    }

    [HumansFact]
    public async Task GetOpenManualTodoItems_DoneItem_LeavesList()
    {
        var (repo, _) = Make();
        var (older, done, newer) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await repo.AddManualTodoItemAsync(new ManualTodoItem { Id = newer, Text = "c", CreatedAt = Now });
        await repo.AddManualTodoItemAsync(new ManualTodoItem { Id = done, Text = "b", CreatedAt = Created });
        await repo.AddManualTodoItemAsync(new ManualTodoItem { Id = older, Text = "a", Amount = 12.5m, CreatedAt = Created.Minus(Duration.FromDays(1)) });

        await repo.MarkManualTodoItemDoneAsync(done, Now);

        (await repo.GetOpenManualTodoItemsAsync()).Select(i => i.Id).Should().BeEquivalentTo([older, newer]);
    }

    private static HoldedCreditorContact Binding(
        Guid userId, string contactId,
        CreditorContactSource source = CreditorContactSource.Auto) => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            HoldedContactId = contactId,
            Source = source,
            CreatedAt = Created,
            UpdatedAt = Created,
        };
}
