using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>Which accounts a payout file may pay, against real rows and Holded at its HTTP edge.</summary>
public sealed class SepaPayoutFlowTests(HumansTestDatabase database) : MoneyFlowTestBase(database)
{
    [HumansFact]
    public async Task Payout_AmountIsOwed_PaysTheClaimedIban()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var account = await OweAsync(member, 30m, 12.50m);

        var xml = await PayOutAsync((account, 42.50m));

        xml.Should().Contain($"<IBAN>{MemberIban}</IBAN>").And.Contain("42.50");
        var transfer = (await TransfersAsync()).Should().ContainSingle().Subject;
        transfer.UserId.Should().Be(member.Id);
        transfer.SupplierAccountNum.Should().Be(account);
        transfer.Amount.Should().Be(42.50m);
        transfer.IsBooked.Should().BeFalse();
        Holded.OwedOn(account).Should().Be(42.50m, "a file pays nothing until the bank does");
    }

    [HumansFact]
    public async Task Payout_AccountInAnUnbookedFile_IsRefused()
    {
        await OpenBooksAsync();
        var account = await OweAsync(await App.CreateMemberAsync("Ada"), 40m);
        await PayOutAsync((account, 15m));

        (await PostPayoutAsync((account, 15m))).StatusCode.Should().Be(HttpStatusCode.Redirect);

        (await TransfersAsync()).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Payout_OneAmountAboveOwed_RefusesTheFile()
    {
        await OpenBooksAsync();
        var ada = await OweAsync(await App.CreateMemberAsync("Ada"), 40m);
        var berta = await OweAsync(await App.CreateMemberAsync("Berta"), 25m);

        (await PostPayoutAsync((ada, 40m), (berta, 25.01m))).StatusCode.Should().Be(HttpStatusCode.Redirect);

        (await TransfersAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Withdraw_UnpaidTransfer_FreesTheAccount()
    {
        await OpenBooksAsync();
        var account = await OweAsync(await App.CreateMemberAsync("Ada"), 40m);
        await PayOutAsync((account, 40m));
        var withdrawn = (await TransfersAsync()).Single();

        await PostOkAsync(Treasurer, "/Finance/Sepa/Withdraw", ("transferId", withdrawn.TransferId.ToString()));
        await PayOutAsync((account, 40m));

        var transfers = await TransfersAsync();
        transfers.Should().HaveCount(2);
        transfers.Single(t => t.TransferId == withdrawn.TransferId).IsWithdrawn.Should().BeTrue();
    }

    [HumansFact]
    public async Task Withdraw_BookedTransfer_IsRefused()
    {
        await OpenBooksAsync();
        var account = await OweAsync(await App.CreateMemberAsync("Ada"), 40m);
        await PayOutAsync((account, 40m));
        Holded.BankPays(40m, BankText(account));
        await SweepAsync();

        var transfer = (await TransfersAsync()).Single();
        await PostOkAsync(Treasurer, "/Finance/Sepa/Withdraw", ("transferId", transfer.TransferId.ToString()));

        (await TransfersAsync()).Single().IsWithdrawn.Should().BeFalse();
    }
}
