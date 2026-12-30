using AwesomeAssertions;
using Humans.Finance.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>A payout's way back from the bank: matched, booked in Holded once and reconciled.</summary>
public sealed class SepaBookingFlowTests(HumansTestDatabase database) : MoneyFlowTestBase(database)
{
    [HumansFact]
    public async Task Book_LineNamesTheAccount_SettlesTheClaim()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(30m, 12.50m);
        var line = Holded.BankPays(42.50m, BankText(account));

        await BookAsync(line);

        var transfer = (await TransfersAsync()).Should().ContainSingle().Subject;
        transfer.HoldedBankMovementId.Should().Be(line.Id);
        transfer.ReconciledAt.Should().NotBeNull();
        transfer.BookedByUserId.Should().Be(Treasurer.Id);
        line.Status.Should().Be("reconciled");
        Holded.Purchases.Should().OnlyContain(p => p.Pending == 0m);
        Holded.OwedOn(account).Should().Be(0m);
        var recon = await App.AsSystemAsync(sp => sp.GetRequiredService<IFinanceService>().GetExpenseReconAsync(null));
        recon.UnavailableReason.Should().BeNull();
    }

    [HumansFact]
    public async Task Sweep_LineNamesTheAccount_WaitsForFinance()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(40m);
        var line = Holded.BankPays(40m, BankText(account));

        await SweepAsync();

        (await TransfersAsync()).Single().IsBooked.Should().BeFalse();
        Holded.Purchases.Single().Payments.Should().BeEmpty();
        Holded.Entries.Should().BeEmpty();
        line.Reconciles.Should().Be(0);
    }

    [HumansFact]
    public async Task Sweep_TransferAlreadyBooked_ReconcilesOnce()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(40m);
        var line = Holded.BankPays(40m, BankText(account));
        await BookAsync(line);

        await SweepAsync();

        Holded.Purchases.Single().Payments.Should().ContainSingle();
        line.Reconciles.Should().Be(1);
    }

    [HumansFact]
    public async Task Book_LineWithoutAccount_Books()
    {
        await OpenBooksAsync();
        await PaidOutAsync(40m);
        var line = Holded.BankPays(40m);

        await BookAsync(line);

        var booked = (await TransfersAsync()).Single();
        booked.IsBooked.Should().BeTrue();
        booked.BookedByUserId.Should().Be(Treasurer.Id);
    }

    [HumansFact]
    public async Task Book_TwoLinesFitOneTransfer_BooksNothing()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(40m);
        var line = Holded.BankPays(40m, BankText(account));
        Holded.BankPays(40m, BankText(account));

        await BookAsync(line);

        (await TransfersAsync()).Single().IsBooked.Should().BeFalse();
        Holded.Purchases.Single().Payments.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Book_HoldedFailsHalfway_RetryPostsTheRest()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(30m, 12.50m);
        var line = Holded.BankPays(42.50m, BankText(account));
        var payments = 0;
        Holded.Fault = request => request.EndsWith("/payments", StringComparison.Ordinal) && ++payments > 1 ? HoldedFault.ServerError : null;

        await BookAsync(line);

        (await TransfersAsync()).Single().IsBooked.Should().BeFalse();
        Holded.OwedOn(account).Should().BeGreaterThan(0m);

        Holded.Fault = null;
        await BookAsync(line);

        (await TransfersAsync()).Single().IsBooked.Should().BeTrue();
        Holded.OwedOn(account).Should().Be(0m);
        Holded.Purchases.Should().OnlyContain(p => p.Payments.Count == 1);
    }

    [HumansFact]
    public async Task Book_HoldedLosesTheAnswer_NeverPaysTwice()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(40m);
        var line = Holded.BankPays(40m, BankText(account));
        Holded.Fault = request => request.EndsWith("/payments", StringComparison.Ordinal) ? HoldedFault.ServerErrorAfterSaving : null;

        await BookAsync(line);
        Holded.Fault = null;
        await BookAsync(line);

        (await TransfersAsync()).Single().IsBooked.Should().BeTrue();
        Holded.Purchases.Single().Payments.Sum(p => p.Amount).Should().Be(40m);
        Holded.Entries.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Book_LessIsOwedNow_PostsRemainderAsEntry()
    {
        await OpenBooksAsync();
        var account = await PaidOutAsync(40m);
        // Settled by hand on an earlier day, after the file went to the bank.
        Holded.SettleByHand(Holded.Purchases.Single(), 25m);
        var line = Holded.BankPays(40m, BankText(account));

        await BookAsync(line);

        (await TransfersAsync()).Single().IsBooked.Should().BeTrue();
        Holded.Purchases.Single().Pending.Should().Be(0m);
        Holded.Entries.Single(l => l.Account == account).Debit.Should().Be(25m);
    }

    [HumansFact]
    public async Task Book_SameLineTwice_PaysOnce()
    {
        await OpenBooksAsync();
        await PaidOutAsync(40m);
        var line = Holded.BankPays(40m);

        await BookAsync(line);
        await BookAsync(line);

        Holded.Purchases.Single().Payments.Should().ContainSingle();
        Holded.Entries.Should().BeEmpty("a second booking of a paid claim posts as an entry");
    }

    /// <summary>A member owed <paramref name="amounts"/>, all of it in a payout file.</summary>
    private async Task<int> PaidOutAsync(params decimal[] amounts)
    {
        var account = await OweAsync(await App.CreateMemberAsync("Ada"), amounts);
        await PayOutAsync((account, amounts.Sum()));
        return account;
    }
}
