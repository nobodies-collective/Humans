using AwesomeAssertions;
using Humans.Expenses.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Humans.Preapprovals.Contracts;
using Humans.Preapprovals.Data;
using Humans.Preapprovals.Domain;
using Microsoft.Extensions.DependencyInjection;
using NodaTime.Text;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>Money promised before it is spent, and the one report each grant pays.</summary>
public sealed class PreapprovalFlowTests(HumansTestDatabase database) : MoneyFlowTestBase(database)
{
    [HumansFact]
    public async Task Claim_AboveTheGrant_PaysTheGrant()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var program = await OpenProgramAsync(perPerson: 50m);
        var grant = await IssueAsync(program, member);
        var report = await DraftAsync(member, grant, 80m);

        await PostOkAsync(member, $"/Expenses/{report}/Submit");
        await PostOkAsync(Treasurer, $"/Expenses/{report}/Approve");

        var approved = await ReportAsync(report);
        approved.Status.Should().Be(ExpenseReportStatus.Approved);
        approved.MaxAmount.Should().Be(50m);
        approved.BudgetCategoryId.Should().BeNull("a pre-approved claim sits outside the budget");
        (await GrantAsync(grant)).Status.Should().Be(GrantStatus.Consumed);
    }

    [HumansFact]
    public async Task Submit_GrantHeldByAnotherReport_IsRefused()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var grant = await IssueAsync(await OpenProgramAsync(perPerson: 50m), member);
        var first = await DraftAsync(member, grant, 20m);
        var second = await DraftAsync(member, grant, 20m);

        await Task.WhenAll(member.PostAsync($"/Expenses/{first}/Submit"), member.PostAsync($"/Expenses/{second}/Submit"));

        var statuses = new[] { (await ReportAsync(first)).Status, (await ReportAsync(second)).Status };
        statuses.Should().BeEquivalentTo([ExpenseReportStatus.Draft, ExpenseReportStatus.Submitted]);
    }

    [HumansFact]
    public async Task Withdraw_ReportHoldsGrant_FreesIt()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var grant = await IssueAsync(await OpenProgramAsync(perPerson: 50m), member);
        var report = await DraftAsync(member, grant, 20m);
        await PostOkAsync(member, $"/Expenses/{report}/Submit");
        (await GrantAsync(grant)).Status.Should().Be(GrantStatus.Claimed);

        await PostOkAsync(member, $"/Expenses/{report}/Withdraw");

        (await GrantAsync(grant)).Status.Should().Be(GrantStatus.Open);
    }

    [HumansFact]
    public async Task Approve_GrantWasRevoked_IsRefused()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var program = await OpenProgramAsync(perPerson: 50m);
        var grant = await IssueAsync(program, member);
        var report = await DraftAsync(member, grant, 20m);
        await PostOkAsync(member, $"/Expenses/{report}/Submit");

        await PostOkAsync(Treasurer, $"/Preapprovals/Admin/{program}/Grants/{grant}/Revoke", ("reason", "Test"));
        await PostOkAsync(Treasurer, $"/Expenses/{report}/Approve");

        (await ReportAsync(report)).Status.Should().Be(ExpenseReportStatus.Submitted);
    }

    private async Task<Guid> OpenProgramAsync(decimal perPerson)
    {
        await PostOkAsync(Treasurer, "/Preapprovals/Admin/New",
            ("Name", "Artists"), ("Kind", nameof(ProgramKind.FixedPerPerson)), ("PerPersonAmount", Money(perPerson)),
            ("HoldedAccountNumber", ExpenseAccount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("AcceptsApplications", "false"), ("Status", nameof(ProgramStatus.Open)),
            ("ClaimBy", LocalDatePattern.Iso.Format(FakeHolded.Today(App.Clock).PlusDays(30))),
            ("ManagerUserIds[0]", Treasurer.Id.ToString()));
        return (await App.AsSystemAsync(sp => sp.GetRequiredService<IPreapprovalRepository>().GetProgramsAsync())).Single().Id;
    }

    private async Task<Guid> IssueAsync(Guid program, TestMember member)
    {
        (await PostIssueAsync(program, member)).Headers.Location.Should().NotBeNull();
        return (await GrantsAsync(program)).Single(g => g.BeneficiaryUserId == member.Id).Id;
    }

    private Task<HttpResponseMessage> PostIssueAsync(Guid program, TestMember member) =>
        Treasurer.PostAsync($"/Preapprovals/Admin/{program}/Issue", ("userId", member.Id.ToString()));

    private async Task<IReadOnlyList<PreapprovalGrant>> GrantsAsync(Guid program) =>
        [.. (await App.AsSystemAsync(sp => sp.GetRequiredService<IPreapprovalRepository>().GetProgramAsync(program)))!.Grants];

    private async Task<PreapprovalGrant> GrantAsync(Guid id) =>
        (await App.AsSystemAsync(sp => sp.GetRequiredService<IPreapprovalRepository>().GetGrantAsync(id)))!;
}
