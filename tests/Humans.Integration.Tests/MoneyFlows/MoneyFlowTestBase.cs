using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Expenses.Data;
using Humans.Expenses.Domain;
using Humans.Expenses.Jobs;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Jobs;
using Humans.Finance.Services;
using Humans.Holded.Jobs;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>An open budget year with one category booked in Holded, claimed against by real members over HTTP.</summary>
/// <remarks>One collection: the Holded syncs and the push skip their run while another is busy in the same process, so
/// these classes cannot run side by side.</remarks>
[Collection(nameof(MoneyFlows))]
public abstract partial class MoneyFlowTestBase(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private protected const string MemberIban = "ES9121000418450200051332";

    private protected FinanceWebApplicationFactory App => (FinanceWebApplicationFactory)Factory;

    private protected FakeHolded Holded => App.Holded;

    /// <summary>The finance admin who opened the books.</summary>
    private protected TestMember Treasurer { get; private set; } = null!;

    private protected Guid BudgetYearId { get; private set; }

    private protected Guid CategoryId { get; private set; }

    /// <summary>The Holded expense account of the one category.</summary>
    private protected int ExpenseAccount { get; private set; }

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) =>
        new FinanceWebApplicationFactory(connectionString);

    /// <summary>As a finance admin does it: year, group, category, then the accounts in Holded.</summary>
    private protected async Task OpenBooksAsync()
    {
        Treasurer = await App.CreateMemberAsync("Tesorera", FinanceRoles.FinanceAdmin);
        var eventId = await Factory.SeedActiveEventAsync();
        await PostOkAsync(Treasurer, "/Budget/Admin/Years/Create", ("eventSettingsId", eventId.ToString()));
        BudgetYearId = (await App.AsSystemAsync(sp => sp.GetRequiredService<IBudgetRepository>().GetAllYearsAsync(false))).Single().Id;
        await PostOkAsync(Treasurer, $"/Budget/Admin/Years/{BudgetYearId}/UpdateStatus", ("status", nameof(BudgetYearStatus.Active)));
        await PostOkAsync(Treasurer, "/Budget/Admin/Groups/Create",
            ("budgetYearId", BudgetYearId.ToString()), ("name", "Site"), ("isRestricted", "false"));
        var group = (await YearAsync()).Groups.Single(g => g.Name is "Site");
        await PostOkAsync(Treasurer, "/Budget/Admin/Categories/Create",
            ("budgetGroupId", group.Id.ToString()), ("name", "Tools"), ("allocatedAmount", "5000"),
            ("expenditureType", nameof(ExpenditureType.OpEx)), ("budgetYearId", BudgetYearId.ToString()));
        CategoryId = (await YearAsync()).Groups.Single(g => g.Id == group.Id).Categories.Single().Id;
        await PostOkAsync(Treasurer, "/Finance/HoldedAccounts/Provision", ("blockStart", "62900100"), ("addAll", "true"));
        ExpenseAccount = (await App.AsSystemAsync(sp => sp.GetRequiredService<IFinanceRepository>().GetCategoryMapAsync()))
            .Single(m => m.BudgetCategoryId == CategoryId).HoldedAccountNumber;
    }

    private protected async Task<BudgetYearDetail> YearAsync() =>
        (await App.AsSystemAsync(sp => sp.GetRequiredService<IBudgetService>().GetYearByIdAsync(BudgetYearId)))!;

    /// <summary>A draft with one receipt line per amount and the member's IBAN on file.</summary>
    private protected async Task<Guid> DraftAsync(TestMember member, Guid? grantId = null, params decimal[] amounts)
    {
        var created = await PostOkAsync(member, "/Expenses/New",
            ("HoldedAccountNumber", grantId is null ? ExpenseAccount.ToString(CultureInfo.InvariantCulture) : null),
            ("Note", "Test claim"), ("PreapprovalGrantId", grantId?.ToString()));
        var id = Guid.Parse(ReportId().Match(created.Headers.Location!.OriginalString).Value);
        foreach (var amount in amounts)
            await AddReceiptAsync(member, id, amount);
        await PostOkAsync(member, $"/Expenses/{id}/Iban", ("Iban", MemberIban));
        return id;
    }

    private protected async Task<Guid> SubmitAsync(TestMember member, params decimal[] amounts)
    {
        var id = await DraftAsync(member, null, amounts);
        await PostOkAsync(member, $"/Expenses/{id}/Submit");
        (await ReportAsync(id)).Status.Should().Be(Expenses.Contracts.ExpenseReportStatus.Submitted);
        return id;
    }

    private static async Task AddReceiptAsync(TestMember member, Guid report, decimal amount)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent("%PDF-1.4 receipt"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "receipt.pdf");
        form.Add(new StringContent($"Receipt {Money(amount)}"), "Description");
        form.Add(new StringContent(Money(amount)), "Amount");
        form.Add(new StringContent(await member.TokenAsync()), "__RequestVerificationToken");
        var response = await member.Http.PostAsync($"/Expenses/{report}/Lines/Add", form);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.Should().EndWith("/Edit");
    }

    /// <summary>Approves it, books it in Holded and lets the mirrors catch up. Returns the member's creditor account.</summary>
    private protected async Task<int> OweAsync(TestMember member, params decimal[] amounts)
    {
        var id = await SubmitAsync(member, amounts);
        await PostOkAsync(Treasurer, $"/Expenses/{id}/Approve");
        await App.RunJobAsync<HoldedExpenseOutboxJob>();
        await App.RunJobAsync<HoldedSyncJob>();
        return (await App.AsSystemAsync(sp => sp.GetRequiredService<IFinanceService>().GetCreditorContactByUserAsync(member.Id)))!.SupplierAccountNum!.Value;
    }

    private protected Task<HttpResponseMessage> PostPayoutAsync(params (int Account, decimal Amount)[] transfers) =>
        Treasurer.PostAsync("/Finance/Sepa/Generate",
        [
            .. transfers.Select(t => ("selected", (string?)t.Account.ToString(CultureInfo.InvariantCulture))),
            .. transfers.Select(t => ($"amounts[{t.Account.ToString(CultureInfo.InvariantCulture)}]", (string?)Money(t.Amount))),
            ("maxPerTransfer", "1000"),
        ]);

    /// <summary>Generates the payout file and returns its XML.</summary>
    private protected async Task<string> PayOutAsync(params (int Account, decimal Amount)[] transfers)
    {
        var response = await PostPayoutAsync(transfers);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    private protected Task SweepAsync() => App.RunJobAsync<SepaBankBookingJob>();

    /// <summary>Finance presses Book; the booking runs off the request.</summary>
    private protected async Task BookAsync(HoldedBankLine line)
    {
        var transfer = (await TransfersAsync()).Single();
        await PostOkAsync(Treasurer, "/Finance/Sepa/Book", ("transferId", transfer.TransferId.ToString()), ("bankMovementId", line.Id));
        var runner = Factory.Services.GetRequiredService<SepaBookingRunner>();
        while (runner.Run is not { IsRunning: false })
            await Task.Delay(50, TestContext.Current.CancellationToken);
    }

    /// <summary>The bank's own words for a transfer to <paramref name="account"/>.</summary>
    private protected static string BankText(int account) => $"TRANSFERENCIA {account.ToString(CultureInfo.InvariantCulture)} - NCA - Pago";

    private protected Task<IReadOnlyList<SepaPayoutTransferRow>> TransfersAsync() =>
        App.AsSystemAsync(sp => sp.GetRequiredService<IFinanceRepository>().GetSepaPayoutTransferRowsAsync());

    private protected Task<ExpenseReport> ReportAsync(Guid id) =>
        App.AsSystemAsync(sp => sp.GetRequiredService<ExpensesDbContext>().ExpenseReports.AsNoTracking()
            .Include(r => r.Lines).SingleAsync(r => r.Id == id));

    /// <summary>Posts a form the page answers with its usual redirect.</summary>
    private protected static async Task<HttpResponseMessage> PostOkAsync(
        TestMember member, string url, params (string Name, string? Value)[] fields)
    {
        var response = await member.PostAsync(url, fields);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect, "of POST {0}", url);
        return response;
    }

    private protected static string Money(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);

    [GeneratedRegex("[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex ReportId();
}
