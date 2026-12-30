using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json.Serialization;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Expenses.Contracts;
using Humans.Expenses.Models;
using Humans.Expenses.Services;
using Humans.Finance.Contracts;
using Humans.Preapprovals.Contracts;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Humans.Expenses.Mcp;

internal enum ExpenseDraftAction
{
    [JsonStringEnumMemberName("create")] Create,
    [JsonStringEnumMemberName("edit")] Edit,
    [JsonStringEnumMemberName("add_line")] AddLine,
    [JsonStringEnumMemberName("edit_line")] EditLine,
    [JsonStringEnumMemberName("remove_line")] RemoveLine,
    [JsonStringEnumMemberName("attach")] Attach,
    [JsonStringEnumMemberName("remove_file")] RemoveFile,
}

/// <summary>The line types the form offers; travel and no-receipt lines are not a member's to add.</summary>
internal enum ExpenseDraftLineType
{
    [JsonStringEnumMemberName("receipt")] Receipt,
    [JsonStringEnumMemberName("invoice")] Invoice,
}

/// <summary>
/// A member's own expense reports, for an agent preparing one. Narrower than <c>/Expenses</c> on purpose: every
/// write needs the caller's own report in Draft, so a finance admin's reach over other members' and submitted
/// reports stays in the browser, and nothing here submits. Each write leaves an audit entry saying it came through
/// MCP, which a member's own edit in the browser does not. A file arrives as a staged upload and is stored by the
/// same call the upload form makes.
/// </summary>
[McpServerToolType]
[Authorize]
internal sealed class MyExpensesTool(
    IExpenseReportManagement reports,
    IFinanceService finance,
    IPreapprovalService preapprovals,
    IStagedUploads uploads,
    IAuditLogService audit,
    IStringLocalizer<ExpensesResource> localizer)
{
    private const string LineRule = "description: required, 500 characters at most. amount: 0.01 to 1000000.";

    [McpServerTool(Name = "my_expense_reports", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Your own expense reports, newest first, and what a new one can book to: accounts and your open pre-approvals. EUR.")]
    public async Task<MyExpenseReports> ListAsync(
        RequestContext<CallToolRequestParams> context,
        CancellationToken ct = default)
    {
        var userId = UserId(context);
        var own = (await reports.GetForSubmitterAsync(userId, ct)).OrderByDescending(r => r.CreatedAt).ToList();
        var names = await AccountNamesAsync(ct);
        var accounts = (await finance.ListExpenseAccountsAsync(activeOnly: true, ct))
            .OrderByDescending(a => a.IsBudgetCategory)
            .ThenBy(a => a.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.AccountNum);
        var grants = (await PreapprovalGrantQueries.ListClaimableAsync(preapprovals, userId, ct)).OrderBy(g => g.ClaimBy);
        return new MyExpenseReports(
            [.. own.Select(r => new MyExpenseReportRow(
                r.Id, r.Status, r.Note, AccountName(r, names), Money(r.Total), r.Lines.Count(l => l.ParentLineId is null),
                r.CreatedAt.ToIso8601()))],
            [.. accounts.Select(a => new ExpenseAccountRow(a.AccountNum, a.Label, a.IsBudgetCategory ? "yes" : null))],
            [.. grants.Select(g => new ExpensePreapprovalRow(
                g.Id, g.ProgramName, g.Label, Money(g.MaxAmount), g.ClaimBy.ToInvariantDate()))]);
    }

    [McpServerTool(Name = "my_expense_report", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("One of your own expense reports with its lines and files. Missing if it is not yours. EUR.")]
    public async Task<MyExpenseReport?> GetAsync(
        RequestContext<CallToolRequestParams> context,
        [Description("The report id.")] Guid id,
        CancellationToken ct = default) =>
        await OwnAsync(UserId(context), id, ct) is { } report ? View(report, await AccountNamesAsync(ct)) : null;

    [McpServerTool(Name = "my_expense_draft", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Prepare your own draft expense report; you submit it in Humans. EUR. Omitted keeps.")]
    public async Task<object> DraftAsync(
        RequestContext<CallToolRequestParams> context,
        ExpenseDraftAction action,
        [Description("Not for create.")] Guid? report = null,
        [Description("Account number.")] int? account = null,
        [Description("What it is for.")] string? subject = null,
        [Description("Pre-approval id instead of account; empty drops it.")] string? preapproval = null,
        Guid? line = null,
        string? description = null,
        decimal? amount = null,
        [Description("Default receipt.")] ExpenseDraftLineType type = ExpenseDraftLineType.Receipt,
        [Description("Invoice line this receipt backs.")] Guid? proofFor = null,
        [Description("The receipt: an id from upload_links.")] Guid? upload = null,
        CancellationToken ct = default)
    {
        var userId = UserId(context);
        if (action == ExpenseDraftAction.Create)
        {
            if (report is not null) throw new McpException("Create does not take report.");
            return await CreateAsync(userId, account, subject, preapproval, ct);
        }

        if (report is not { } id) throw new McpException("Give report.");
        var draft = await OwnAsync(userId, id, ct) ?? throw new McpException("No such report of yours.");
        if (draft.Status != ExpenseReportStatus.Draft)
            throw new McpException($"This report is {draft.Status}. Only a draft can be changed here.");

        ExpenseError? refusal;
        string done;
        switch (action)
        {
            case ExpenseDraftAction.Edit:
                if (account is null && subject is null && preapproval is null)
                    throw new McpException("Give account, subject or preapproval.");
                var grant = preapproval is null ? draft.PreapprovalGrantId : GrantId(preapproval);
                RefuseAccountWithGrant(account, grant);
                var editedSubject = subject is null ? draft.Note : Blank(subject);
                var editedAccount = account ?? draft.HoldedAccountNumber;
                ValidateHeader(editedAccount, editedSubject, grant is not null);
                refusal = Refusal(await reports.UpdateHeaderAsync(id, editedAccount, editedSubject, grant, ct));
                done = "Changed " + string.Join(", ", new[]
                {
                    account is null ? null : "account", subject is null ? null : "subject", preapproval is null ? null : "pre-approval",
                }.OfType<string>());
                break;
            case ExpenseDraftAction.AddLine:
                var lineType = type == ExpenseDraftLineType.Invoice ? ExpenseLineType.Invoice : ExpenseLineType.Receipt;
                Validate(new AddLineInputModel
                {
                    Description = description ?? "",
                    Amount = amount ?? 0,
                    LineType = lineType,
                    ParentLineId = proofFor,
                }, LineRule);
                var receipt = upload is null ? null : await StagedAsync(upload, ct);
                using (var content = receipt is null ? null : new MemoryStream(receipt.Content))
                {
                    var added = await reports.AddLineAsync(id, description!, amount!.Value, lineType, proofFor,
                        receipt is null ? null : new ExpenseFileUpload(receipt.FileName, receipt.ContentType, content!), ct);
                    refusal = added.Succeeded ? null : added.Error ?? Unknown;
                }
                done = $"Added {(proofFor is null ? "line" : "proof row")} {Describe(description!, amount.Value)}"
                    + (receipt is null ? "" : $" with {receipt.FileName}");
                break;
            case ExpenseDraftAction.EditLine:
                var edited = Line(draft, line);
                if (description is null && amount is null) throw new McpException("Give description or amount.");
                var input = new EditLineInputModel
                {
                    LineId = edited.Id,
                    Description = description ?? edited.Description,
                    Amount = amount ?? edited.Amount,
                    Reason = edited.NoReceiptReason,
                };
                Validate(input, LineRule);
                refusal = Refusal(await reports.UpdateLineAsync(id, input.LineId, input.Description, input.Amount, input.Reason, ct));
                done = $"Changed line {Describe(edited.Description, edited.Amount)} to {Describe(input.Description, input.Amount)}";
                break;
            case ExpenseDraftAction.RemoveLine:
                var removed = Line(draft, line);
                refusal = Refusal(await reports.RemoveLineAsync(id, removed.Id, ct));
                done = $"Removed line {Describe(removed.Description, removed.Amount)}";
                break;
            case ExpenseDraftAction.Attach:
                var target = Line(draft, line);
                var file = await StagedAsync(upload, ct);
                using (var content = new MemoryStream(file.Content))
                    refusal = Refusal(await reports.AttachFileToLineAsync(id, target.Id, file.FileName, file.ContentType, content, ct));
                done = $"Attached {file.FileName} to line {Describe(target.Description, target.Amount)}";
                break;
            case ExpenseDraftAction.RemoveFile:
                var cleared = Line(draft, line);
                if (cleared.Attachment is null) throw new McpException("That line has no file.");
                refusal = Refusal(await reports.RemoveAttachmentFromLineAsync(id, cleared.Id, ct));
                done = $"Removed the file from line {Describe(cleared.Description, cleared.Amount)}";
                break;
            default:
                throw new McpException("Unknown action.");
        }

        if (refusal is not null) return Refused(refusal);
        if (upload is { } stored && action is ExpenseDraftAction.AddLine or ExpenseDraftAction.Attach)
            await uploads.DiscardAsync(stored, ct);
        await AuditAsync(id, userId, done);
        return await SavedAsync(userId, id, ct);
    }

    private async Task<StagedUpload> StagedAsync(Guid? upload, CancellationToken ct) =>
        upload is { } id
            ? await uploads.FindAsync(id, ct) ?? throw new McpException("No such upload waiting: send the file with upload_links first.")
            : throw new McpException("Give upload.");

    private async Task<object> CreateAsync(Guid userId, int? account, string? subject, string? preapproval, CancellationToken ct)
    {
        var grant = preapproval is null ? null : GrantId(preapproval);
        RefuseAccountWithGrant(account, grant);
        var note = subject is null ? null : Blank(subject);
        ValidateHeader(account ?? 0, note, grant is not null);
        var created = await reports.CreateDraftAsync(userId, account ?? 0, note, grant, ct);
        if (created.ReportId is not { } id)
            return created.OutcomeUncertain
                ? Refused(new ExpenseError("Expenses_Flash_DraftOutcomeUnknown", []))
                : Refused(created.Error ?? new ExpenseError("Expenses_Flash_CreateFailed", []));

        await AuditAsync(id, userId, "Created the draft");
        return await SavedAsync(userId, id, ct);
    }

    /// <summary>The caller's own report, or null: another member's is as missing as one that does not exist.</summary>
    private async Task<ExpenseReportDto?> OwnAsync(Guid userId, Guid id, CancellationToken ct) =>
        (await reports.GetForSubmitterAsync(userId, ct)).FirstOrDefault(r => r.Id == id);

    private async Task<MyExpenseReport> SavedAsync(Guid userId, Guid id, CancellationToken ct) =>
        View(await OwnAsync(userId, id, ct) ?? throw new McpException("Saved, but the report could not be read back."),
            await AccountNamesAsync(ct));

    private Task AuditAsync(Guid reportId, Guid userId, string done) =>
        audit.LogAsync(ExpensesAuditActions.ExpenseEditedThroughMcp, ExpensesAuditSubjectTypes.Report, reportId,
            $"{done} through MCP.", targetId: userId, targetType: AuditSubjectTypes.User);

    private async Task<Dictionary<int, string>> AccountNamesAsync(CancellationToken ct) =>
        (await finance.ListExpenseAccountsAsync(activeOnly: false, ct))
        .GroupBy(a => a.AccountNum)
        .ToDictionary(g => g.Key, g => g.First().Label);

    private static MyExpenseReport View(ExpenseReportDto r, Dictionary<int, string> accountNames) => new(
        r.Id, r.Status, r.Note, r.HoldedAccountNumber == 0 ? null : r.HoldedAccountNumber, AccountName(r, accountNames),
        r.PreapprovalGrantId, Money(r.Total), r.MaxAmount is { } cap ? Money(cap) : null, r.CreatedAt.ToIso8601(),
        r.SubmittedAt.ToIso8601(), r.LastRejectionReason, $"/Expenses/{r.Id}",
        [.. r.Lines.OrderBy(l => l.SortOrder).Select(l => new MyExpenseLine(
            l.Id, l.LineType, l.Description, Money(l.Amount), l.Attachment?.OriginalFileName, l.Attachment?.SizeBytes,
            l.ParentLineId, l.NoReceiptReason, l.Declined ? l.DeclinedReason ?? "yes" : null))]);

    private static string? AccountName(ExpenseReportDto report, Dictionary<int, string> names) =>
        names.GetValueOrDefault(report.HoldedAccountNumber);

    private static ExpenseLineDto Line(ExpenseReportDto draft, Guid? line) =>
        line is { } id
            ? draft.Lines.FirstOrDefault(l => l.Id == id) ?? throw new McpException("No such line on this report.")
            : throw new McpException("Give line.");

    private static Guid? GrantId(string preapproval) =>
        preapproval.Length == 0 ? null
        : Guid.TryParse(preapproval, out var id) ? id
        : throw new McpException("preapproval: not an id.");

    /// <summary>The service books a pre-approved report to the grant's account and would drop this one unsaid.</summary>
    private static void RefuseAccountWithGrant(int? account, Guid? grant)
    {
        if (account is not null && grant is not null)
            throw new McpException("The pre-approval sets the account. Pass an empty preapproval to choose one.");
    }

    /// <summary>Blank is no subject, as the form posts it.</summary>
    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text;

    /// <summary>The new-report form's rules. A pre-approval brings its own account, so none is needed with one.</summary>
    private static void ValidateHeader(int account, string? subject, bool preapproved)
    {
        var model = new ExpenseNewViewModel { HoldedAccountNumber = account, Note = subject };
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        if (errors.Any(e => !preapproved || !e.MemberNames.Contains(nameof(model.HoldedAccountNumber), StringComparer.Ordinal)))
            throw new McpException("account: required unless preapproval is given. subject: 500 characters at most.");
    }

    private static void Validate(object model, string rule)
    {
        if (!Validator.TryValidateObject(model, new ValidationContext(model), null, validateAllProperties: true))
            throw new McpException(rule);
    }

    private static readonly ExpenseError Unknown = new("Expenses_Flash_ReportUpdateFailed", []);

    private static ExpenseError? Refusal(ExpenseMutationResult result) =>
        result.Succeeded ? null : result.Error ?? Unknown;

    /// <summary>
    /// The service's own refusal, in the words the page would show. A result, not an exception: exception text is
    /// never localized.
    /// </summary>
    private CallToolResult Refused(ExpenseError refusal) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = refusal.Text(localizer) }],
    };

    private static Guid UserId(RequestContext<CallToolRequestParams> context) =>
        context.User?.GetUserId() ?? throw new McpException("Sign in first.");

    private static string Describe(string description, decimal amount) => $"\"{description}\" ({Money(amount)})";

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record MyExpenseReports(
    IReadOnlyList<MyExpenseReportRow> Reports, IReadOnlyList<ExpenseAccountRow> Accounts,
    IReadOnlyList<ExpensePreapprovalRow> Preapprovals);

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record MyExpenseReportRow(
    Guid Id, ExpenseReportStatus Status, string? Subject, string? Account, string Total, int Lines, string Created);

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record ExpenseAccountRow(int Account, string Name, string? BudgetCategory);

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record ExpensePreapprovalRow(Guid Id, string Program, string? Label, string Max, string ClaimBy);

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record MyExpenseReport(
    Guid Id, ExpenseReportStatus Status, string? Subject, int? Account, string? AccountName, Guid? Preapproval,
    string Total, string? Cap, string Created, string? Submitted, string? Rejected, string Page,
    IReadOnlyList<MyExpenseLine> Lines);

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record MyExpenseLine(
    Guid Id, ExpenseLineType Type, string Description, string Amount, string? File, long? FileBytes, Guid? ProofFor,
    string? NoReceiptReason, string? Declined);
