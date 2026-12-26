using System.Net;
using AwesomeAssertions;
using Humans.Expenses.Contracts;
using Humans.Expenses.Data;
using Humans.Expenses.Jobs;
using Humans.Finance.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>A claim from draft to Holded: who may decide on it, what it pays, and what a failing Holded leaves behind.</summary>
public sealed class ExpenseClaimFlowTests(HumansTestDatabase database) : MoneyFlowTestBase(database)
{
    [HumansFact]
    public async Task Approve_OwnReportAsMember_IsRefused()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var id = await SubmitAsync(member, 40m);

        (await member.PostAsync($"/Expenses/{id}/Endorse")).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await member.PostAsync($"/Expenses/{id}/Approve")).StatusCode.Should().NotBe(HttpStatusCode.OK);

        (await ReportAsync(id)).Status.Should().Be(ExpenseReportStatus.Submitted);
    }

    [HumansFact]
    public async Task Approve_OwnReportAsFinance_NamesTheSigner()
    {
        await OpenBooksAsync();
        var id = await SubmitAsync(Treasurer, 40m);

        await PostOkAsync(Treasurer, $"/Expenses/{id}/Approve");

        var report = await ReportAsync(id);
        report.Status.Should().Be(ExpenseReportStatus.Approved);
        report.ApprovedByUserId.Should().Be(Treasurer.Id);
    }

    [HumansFact]
    public async Task Approve_CapBelowTotal_BooksOnlyTheCap()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var id = await SubmitAsync(member, 30m, 20m, 10m);

        await PostOkAsync(Treasurer, $"/Expenses/{id}/Approve", ("MaxAmount", "42"));
        await App.RunJobAsync<HoldedExpenseOutboxJob>();

        Holded.Purchases.Select(p => p.Total).Should().Equal(30m, 12m);
        Holded.Purchases.Should().OnlyContain(p => p.Attachments == 1);
    }

    [HumansFact]
    public async Task Push_HoldedFailsHalfway_RetryBooksEachLineOnce()
    {
        await OpenBooksAsync();
        var member = await App.CreateMemberAsync("Ada");
        var id = await SubmitAsync(member, 30m, 12.50m);
        await PostOkAsync(Treasurer, $"/Expenses/{id}/Approve");
        var created = 0;
        Holded.Fault = request => request is "POST /api/v2/purchases" && ++created == 2 ? HoldedFault.ServerError : null;

        await App.RunJobAsync<HoldedExpenseOutboxJob>();
        Holded.Fault = null;
        App.Clock.Advance(NodaTime.Duration.FromDays(1));
        await App.RunJobAsync<HoldedExpenseOutboxJob>();

        Holded.Purchases.Select(p => p.Total).Should().Equal(30m, 12.50m);
        Holded.Purchases.Should().OnlyContain(p => p.ApprovedAt != null);
        (await ReportAsync(id)).Lines.Should().OnlyContain(l => l.HoldedDocId != null);
    }

    [HumansFact]
    public async Task Approve_PostedTwiceAtOnce_QueuesOnePush()
    {
        await OpenBooksAsync();
        var id = await SubmitAsync(await App.CreateMemberAsync("Ada"), 40m);

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Treasurer.PostAsync($"/Expenses/{id}/Approve")));

        (await App.AsSystemAsync(sp => sp.GetRequiredService<ExpensesDbContext>().HoldedExpenseOutboxEvents
            .CountAsync(e => e.ExpenseReportId == id))).Should().Be(1);
    }

    [HumansFact]
    public async Task Approve_ReportIsBooked_CountsAgainstTheCategory()
    {
        await OpenBooksAsync();
        await OweAsync(await App.CreateMemberAsync("Ada"), 30m, 12.50m);

        var actuals = await App.AsSystemAsync(sp => sp.GetRequiredService<IFinanceService>()
            .GetActualsForYearAsync(FakeHolded.Today(App.Clock).Year));

        actuals.Single(a => a.BudgetCategoryId == CategoryId).Actual.Should().Be(42.50m);
    }
}
