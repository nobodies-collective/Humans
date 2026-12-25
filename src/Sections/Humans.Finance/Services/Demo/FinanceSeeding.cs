using System.Security.Cryptography;
using System.Text;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Base.Helpers;
using Humans.Base.Interfaces;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using NodaTime;

namespace Humans.Finance.Services.Demo;

/// <summary>
/// The demo story's writes to Finance's own tables. The normal writes create the account, contact or payment in Holded
/// first, and Holded has no test company, so these store the row alone and call nobody. They take the actor and check
/// no permission: only the demo story uses this, and Production never registers it.
/// </summary>
internal sealed class FinanceSeeding(
    IFinanceRepository repo, IAuditLogService audit, IOrgTimeZone orgTimeZone, IClock clock) : IApplicationService
{
    // Stored on audit rows by the normal writes; the same names, so both read back together.
    private const string TodoSubjectType = "FinanceManualTodoItem";

    // Published example IBAN.
    private static readonly SepaDebtor DemoDebtor =
        new("Demo Association", "ES7921000813610123456789", null, "ES00000X00000000");

    /// <summary>Adds the account, or puts a retired one back in the pickers. Returns the stored row's id.</summary>
    public async Task<Guid> SaveManagedAccountAsync(
        Guid id, int number, string label, bool isActive, Guid actorUserId, CancellationToken ct)
    {
        var now = clock.GetCurrentInstant();
        await repo.UpsertManagedAccountAsync(new HoldedManagedAccount
        {
            Id = id,
            HoldedAccountNumber = number,
            HoldedAccountId = DemoAccountId(number),
            Label = label,
            IsActive = isActive,
            CreatedAt = now,
            UpdatedAt = now,
        }, ct);
        await audit.LogAsync(FinanceAuditActions.HoldedExpenseAccountCreated, Service.HoldedExpenseAccount, Guid.Empty,
            $"Demo: added expense account {number} '{label}', in Humans only", actorUserId);
        return (await repo.GetManagedAccountsAsync(ct)).Single(a => a.HoldedAccountNumber == number).Id;
    }

    public async Task<bool> IsMappedAsync(Guid budgetCategoryId, CancellationToken ct) =>
        (await repo.GetCategoryMapAsync(ct)).Any(m => m.BudgetCategoryId == budgetCategoryId);

    /// <summary>Returns the category that has the account. A reset leaves the map as it is and an account belongs to one
    /// category, so the next demo generation meets the last one's row.</summary>
    public async Task<Guid> MapCategoryAsync(
        Guid budgetCategoryId, int number, string tag, Guid actorUserId, CancellationToken ct)
    {
        if ((await repo.GetCategoryMapAsync(ct)).FirstOrDefault(
                m => m.BudgetCategoryId == budgetCategoryId || m.HoldedAccountNumber == number) is { } mapped)
            return mapped.BudgetCategoryId;
        var now = clock.GetCurrentInstant();
        await repo.AddCategoryMapAsync(new HoldedCategoryMap
        {
            Id = Guid.NewGuid(),
            BudgetCategoryId = budgetCategoryId,
            HoldedAccountNumber = number,
            HoldedAccountId = DemoAccountId(number),
            Tag = tag,
            CreatedAt = now,
            UpdatedAt = now,
        }, ct);
        await audit.LogAsync(FinanceAuditActions.HoldedCategoryAccountProvisioned, Service.HoldedExpenseAccount,
            budgetCategoryId, $"Demo: mapped expense account {number}, in Humans only", actorUserId);
        return budgetCategoryId;
    }

    public async Task<IReadOnlyList<SepaPayoutTransferRow>> GetPayoutAsync(Guid fileId, CancellationToken ct) =>
        [.. (await repo.GetSepaPayoutTransferRowsAsync(ct)).Where(r => r.FileId == fileId)];

    /// <summary>One payout file with its transfers already in the states given. The XML is a real, valid file from an
    /// invented association; no bank ever gets it, and nobody is emailed.</summary>
    public async Task AddPayoutAsync(
        Guid fileId, Instant generatedAt, IReadOnlyList<DemoTransfer> payees, Guid actorUserId, CancellationToken ct)
    {
        if ((await GetPayoutAsync(fileId, ct)).Count > 0) return;

        var transfers = payees.Select(p => new SepaPayoutTransfer
        {
            Id = Guid.NewGuid(),
            FileId = fileId,
            UserId = p.UserId,
            SupplierAccountNum = p.AccountNum,
            HoldedContactId = $"demo-contact-{p.AccountNum}",
            CreditorName = SepaText.Normalize(p.Name, SepaPaymentFileBuilder.MaxNameLength),
            Iban = p.Iban,
            IbanMasked = IbanFormatter.Mask(p.Iban),
            Amount = p.Amount,
            BookedAt = p.BookedAt,
            BookedByUserId = p.BookedAt is null || p.BookedBySweep ? null : actorUserId,
            HoldedBankMovementId = p.BookedAt is null ? null : $"demo-line-{fileId.ToString("N")[..8]}-{p.AccountNum}",
            HoldedPaymentRefs = p.PaymentRefs,
            ReconciledAt = p.ReconciledAt,
            WithdrawnAt = p.WithdrawnAt,
            WithdrawnByUserId = p.WithdrawnAt is null ? null : actorUserId,
        }).ToList();

        var xml = SepaPaymentFileBuilder.Build(new SepaPaymentFileRequest(
            MsgId: "M" + fileId.ToString("N"),
            CreatedAt: generatedAt,
            RequestedExecutionDate: generatedAt.InZone(orgTimeZone.Zone).Date,
            Debtor: DemoDebtor,
            MaxAmountPerTransfer: payees.Max(p => p.Amount),
            Transfers: [.. transfers.Select(t => new SepaTransfer(t.CreditorName, t.Iban, t.Amount, t.SupplierAccountNum))])
        { CreationTimeZone = orgTimeZone.Zone });
        var fileName = $"demo-association-{generatedAt.InZone(orgTimeZone.Zone).LocalDateTime.ToFileTimestamp()}-"
                       + $"{fileId.ToString("N")[..8]}.xml";

        await repo.AddSepaPayoutAsync(new SepaPayoutFile
        {
            Id = fileId,
            GeneratedAt = generatedAt,
            GeneratedByUserId = actorUserId,
            FileName = fileName,
            Checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(xml))).ToLowerInvariant(),
            Xml = xml,
        }, transfers, ct);
        foreach (var t in transfers)
            await audit.LogAsync(FinanceAuditActions.SepaPayoutTransfer, nameof(SepaPayoutTransfer), t.Id,
                $"Demo: SEPA payout {t.Amount.ToEuro()} to {t.IbanMasked} on creditor account {t.SupplierAccountNum} "
                + $"(file {fileName}). No bank received it.",
                actorUserId, t.UserId, AuditSubjectTypes.User);
    }

    /// <summary>Withdraws what the page would still let a finance admin withdraw. Unlike there, no member is
    /// emailed.</summary>
    public async Task WithdrawOpenTransfersAsync(Guid fileId, Guid actorUserId, CancellationToken ct)
    {
        var open = (await GetPayoutAsync(fileId, ct)).Where(r => Service.WithdrawRefusal(r) is null).ToList();
        if (open.Count == 0) return;
        await repo.SaveSepaTransfersWithdrawnAsync(
            [.. open.Select(r => r.TransferId)], clock.GetCurrentInstant(), actorUserId, ct);
        foreach (var r in open)
            await audit.LogAsync(FinanceAuditActions.SepaPayoutTransferWithdrawn, nameof(SepaPayoutTransfer),
                r.TransferId,
                $"Demo: withdrew the SEPA payout {r.Amount.ToEuro()} to {r.IbanMasked} on creditor account "
                + $"{r.SupplierAccountNum} (file {r.FileName}) at the demo reset.",
                actorUserId, r.UserId, AuditSubjectTypes.User);
    }

    public async Task<bool> IsTodoItemOpenAsync(Guid id, CancellationToken ct) =>
        (await repo.GetOpenManualTodoItemsAsync(ct)).Any(i => i.Id == id);

    public async Task AddTodoItemAsync(
        Guid id, string text, decimal? amount, Instant createdAt, Guid actorUserId, CancellationToken ct)
    {
        if (await IsTodoItemOpenAsync(id, ct)) return;
        await repo.AddManualTodoItemAsync(
            new ManualTodoItem { Id = id, Text = text, Amount = amount, CreatedAt = createdAt }, ct);
        await audit.LogAsync(FinanceAuditActions.FinanceManualTodoItemAdded, TodoSubjectType, id,
            $"Demo: to-do item added: {text}", actorUserId);
    }

    public async Task CompleteTodoItemAsync(Guid id, Guid actorUserId, CancellationToken ct)
    {
        if (await repo.MarkManualTodoItemDoneAsync(id, clock.GetCurrentInstant(), ct))
            await audit.LogAsync(FinanceAuditActions.FinanceManualTodoItemDone, TodoSubjectType, id,
                "Demo: to-do item marked done at the demo reset", actorUserId);
    }

    /// <summary>Whether any day of the chart's current or previous year is stored, by the demo or by the nightly
    /// job.</summary>
    public async Task<bool> HasDifferencesAsync(CancellationToken ct)
    {
        var year = clock.GetCurrentInstant().InZone(orgTimeZone.Zone).Year;
        return (await repo.GetDailyAccountDifferencesAsync(year, ct)).Count > 0
               || (await repo.GetDailyAccountDifferencesAsync(year - 1, ct)).Count > 0;
    }

    public async Task AddDifferencesAsync(IReadOnlyList<DailyAccountDifferenceVm> days, CancellationToken ct)
    {
        var now = clock.GetCurrentInstant();
        foreach (var day in days)
            await repo.UpsertDailyAccountDifferenceAsync(
                new DailyAccountDifference { Date = day.Date, Difference = day.Difference, RecordedAt = now }, ct);
    }

    // Holded's own ids are 24 hex characters, so this can never name a real account.
    private static string DemoAccountId(int number) => $"demo-account-{number}";
}

/// <summary>One transfer of a demo payout file, in the state it should show.</summary>
internal sealed record DemoTransfer(Guid UserId, string Name, string Iban, int AccountNum, decimal Amount)
{
    public Instant? BookedAt { get; init; }

    public bool BookedBySweep { get; init; }

    public Instant? ReconciledAt { get; init; }

    /// <summary>On an unbooked transfer, what a stopped booking left behind.</summary>
    public string? PaymentRefs { get; init; }

    public Instant? WithdrawnAt { get; init; }
}
