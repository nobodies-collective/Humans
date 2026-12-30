using System.Security.Claims;
using System.Text.Json;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Interfaces;
using Humans.Budget.Contracts;
using Humans.Expenses.Contracts;
using Humans.Expenses.Data;
using Humans.Expenses.Domain;
using Humans.Expenses.Mcp;
using Humans.Expenses.Services;
using Humans.Finance.Contracts;
using Humans.Holded.Contracts;
using Humans.Permissions.Contracts;
using Humans.Preapprovals.Contracts;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Expenses.Tests.Mcp;

/// <summary>
/// The tool over the real service and repository, so its own-draft rule is tested against what the service would
/// otherwise let a finance admin do.
/// </summary>
public sealed class MyExpensesToolTests
{
    private const int Account = 62900900;

    private readonly Guid _member = Guid.NewGuid();
    private readonly DbContextOptions<ExpensesDbContext> _options = TestDbOptions.InMemory<ExpensesDbContext>();
    private readonly FakeCurrentUserContext _caller = new();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly InMemoryFileStorage _files = new();
    private readonly Staging _staged = new();
    private readonly MyExpensesTool _tool;

    public MyExpensesToolTests()
    {
        var finance = Substitute.For<IFinanceService>();
        finance.ListExpenseAccountsAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns([new ExpenseAccountOption(Account, "acc-servers", "Servers", IsBudgetCategory: false, IsActive: true)]);
        var users = Substitute.For<IUserService>();
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => UserInfo.Create(new User { Id = call.Arg<Guid>() }, [], [], null));
        var preapprovals = Substitute.For<IPreapprovalService>();
        preapprovals.GetGrantsAsync(Arg.Any<CancellationToken>()).Returns([]);
        var budget = Substitute.For<IBudgetService>();

        var service = new ExpenseReportService(
            new ExpenseRepository(new TestDbContextFactory<ExpensesDbContext>(_options)),
            new ExpenseCaller(_caller, _roles, budget, Substitute.For<IPermissionService>(), preapprovals),
            _files, budget, users, _roles, _audit, Substitute.For<IAuditViewerService>(), Substitute.For<IHoldedService>(),
            finance, Substitute.For<IFinanceWrite>(), preapprovals, Substitute.For<IPreapprovalWrite>(),
            new FakeClock(Instant.FromUtc(2026, 12, 30, 12, 0)), NullLogger<ExpenseReportService>.Instance);
        _tool = new MyExpensesTool(service, finance, preapprovals, _staged, _audit,
            new StringLocalizer<ExpensesResource>(new ResourceManagerStringLocalizerFactory(
                Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance)));
    }

    [HumansFact]
    public async Task Draft_NineInvoices_TotalsAsDraft()
    {
        var report = await CreateAsync();
        foreach (var month in new[] { "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" })
            await DraftAsync(ExpenseDraftAction.AddLine, report, description: $"Hetzner server, {month} 2026", amount: 38.31m,
                upload: _staged.Add($"hetzner-{month}.pdf"));
        await DraftAsync(ExpenseDraftAction.AddLine, report, description: "Google Workspace, Feb 2026", amount: 66.81m,
            upload: _staged.Add("google-feb.pdf"));
        await DraftAsync(ExpenseDraftAction.AddLine, report, description: "Google Workspace, Mar 2026", amount: 144.19m,
            upload: _staged.Add("google-mar.pdf"));
        var saved = await DraftAsync(ExpenseDraftAction.AddLine, report,
            description: "Anthropic, 2 May 2026 (USD 24.20)", amount: 22.40m, upload: _staged.Add("anthropic.pdf"));

        var view = saved.Should().BeOfType<MyExpenseReport>().Subject;
        view.Status.Should().Be(ExpenseReportStatus.Draft);
        view.Lines.Should().HaveCount(9).And.OnlyContain(l => l.File != null);
        view.Total.Should().Be("463.26");
        _files.Files.Should().HaveCount(9);
        _staged.Waiting.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Draft_EachWrite_LeavesMcpAuditEntry()
    {
        var report = await CreateAsync();
        var line = await AddLineAsync(report, "Hetzner server", 38.31m);
        await DraftAsync(ExpenseDraftAction.EditLine, report, line: line, amount: 40m);
        await DraftAsync(ExpenseDraftAction.RemoveLine, report, line: line);

        Audited("Created the draft through MCP.");
        Audited("Added line \"Hetzner server\" (38.31) through MCP.");
        Audited("Changed line \"Hetzner server\" (38.31) to \"Hetzner server\" (40.00) through MCP.");
        Audited("Removed line \"Hetzner server\" (40.00) through MCP.");
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Draft_AnotherMembersDraft_Refused(bool financeAdmin)
    {
        var theirs = await SeedAsync(Guid.NewGuid(), ExpenseReportStatus.Draft);
        As(_member, financeAdmin);

        foreach (var action in Enum.GetValues<ExpenseDraftAction>().Where(a => a != ExpenseDraftAction.Create))
        {
            var act = () => _tool.DraftAsync(Context(), action, theirs.Report, account: Account, line: theirs.Line,
                description: "Mine now", amount: 1m, upload: _staged.Add("mine.pdf"));

            (await act.Should().ThrowAsync<McpException>()).WithMessage("No such report of yours.");
        }

        (await StoredAsync(theirs.Report)).Should().BeEquivalentTo(theirs.Stored);
    }

    [HumansTheory]
    [InlineData(ExpenseReportStatus.Submitted, false)]
    [InlineData(ExpenseReportStatus.Submitted, true)]
    [InlineData(ExpenseReportStatus.CoordinatorEndorsed, true)]
    [InlineData(ExpenseReportStatus.Approved, true)]
    [InlineData(ExpenseReportStatus.Withdrawn, false)]
    public async Task Draft_OwnReportPastDraft_Refused(ExpenseReportStatus status, bool financeAdmin)
    {
        var mine = await SeedAsync(_member, status);
        As(_member, financeAdmin);

        foreach (var action in Enum.GetValues<ExpenseDraftAction>().Where(a => a != ExpenseDraftAction.Create))
        {
            var act = () => _tool.DraftAsync(Context(), action, mine.Report, account: Account, line: mine.Line,
                description: "Changed", amount: 1m, upload: _staged.Add("late.pdf"));

            (await act.Should().ThrowAsync<McpException>())
                .WithMessage($"This report is {status}. Only a draft can be changed here.");
        }

        (await StoredAsync(mine.Report)).Should().BeEquivalentTo(mine.Stored);
    }

    [HumansFact]
    public async Task Draft_EveryActionOnAReadyDraft_NeverSubmits()
    {
        var mine = await SeedAsync(_member, ExpenseReportStatus.Draft);
        As(_member);

        await DraftAsync(ExpenseDraftAction.Edit, mine.Report, subject: "Servers 2026");
        var added = await AddLineAsync(mine.Report, "Extra", 5m);
        await DraftAsync(ExpenseDraftAction.EditLine, mine.Report, line: added, description: "Extra, corrected");
        await DraftAsync(ExpenseDraftAction.RemoveLine, mine.Report, line: added);
        await DraftAsync(ExpenseDraftAction.RemoveFile, mine.Report, line: mine.Line);

        var stored = await StoredAsync(mine.Report);
        stored.Status.Should().Be(ExpenseReportStatus.Draft);
        stored.SubmittedAt.Should().BeNull();
        stored.Note.Should().Be("Servers 2026");
        stored.Lines.Should().ContainSingle().Which.AttachmentId.Should().BeNull();
    }

    [HumansFact]
    public async Task Draft_AttachUpload_ReplacesTheLinesFile()
    {
        var mine = await SeedAsync(_member, ExpenseReportStatus.Draft);
        As(_member);

        var saved = await DraftAsync(ExpenseDraftAction.Attach, mine.Report, line: mine.Line, upload: _staged.Add("invoice.pdf"));

        saved.Should().BeOfType<MyExpenseReport>().Which.Lines.Should().ContainSingle().Which.File.Should().Be("invoice.pdf");
        _staged.Waiting.Should().BeEmpty();
        Audited("Attached invoice.pdf to line \"Seeded\" (10.00) through MCP.");
    }

    [HumansFact]
    public async Task Draft_UploadOfARefusedType_AddsNoLine()
    {
        var report = await CreateAsync();
        var upload = _staged.Add("invoice.exe", "application/octet-stream");

        var answer = await DraftAsync(ExpenseDraftAction.AddLine, report, description: "Hetzner", amount: 38.31m, upload: upload);

        answer.Should().BeOfType<CallToolResult>().Which.IsError.Should().BeTrue();
        (await StoredAsync(report)).Lines.Should().BeEmpty();
        _staged.Waiting.Should().Contain(upload, "a refused file is left for the program");
    }

    [HumansFact]
    public async Task Draft_UploadNotWaiting_Refused()
    {
        var report = await CreateAsync();

        var act = () => DraftAsync(ExpenseDraftAction.AddLine, report, description: "Hetzner", amount: 38.31m, upload: Guid.NewGuid());

        (await act.Should().ThrowAsync<McpException>())
            .WithMessage("No such upload waiting: send the file with upload_links first.");
        (await StoredAsync(report)).Lines.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Draft_EditAccountOnPreapprovedDraft_Refused()
    {
        var mine = await SeedAsync(_member, ExpenseReportStatus.Draft);
        await using (var db = new ExpensesDbContext(_options))
        {
            (await db.ExpenseReports.SingleAsync(r => r.Id == mine.Report)).PreapprovalGrantId = Guid.NewGuid();
            await db.SaveChangesAsync();
        }
        As(_member);

        var act = () => _tool.DraftAsync(Context(), ExpenseDraftAction.Edit, mine.Report, account: Account);

        (await act.Should().ThrowAsync<McpException>())
            .WithMessage("The pre-approval sets the account. Pass an empty preapproval to choose one.");
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task Draft_CreateWithAccountBesidePreapproval_Refused()
    {
        As(_member);

        var act = () => _tool.DraftAsync(Context(), ExpenseDraftAction.Create, account: Account, preapproval: Guid.NewGuid().ToString());

        (await act.Should().ThrowAsync<McpException>())
            .WithMessage("The pre-approval sets the account. Pass an empty preapproval to choose one.");
    }

    [HumansFact]
    public async Task Draft_SignedOut_Refused()
    {
        var context = Context();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());

        var act = () => _tool.DraftAsync(context, ExpenseDraftAction.Create, account: Account);

        (await act.Should().ThrowAsync<McpException>()).WithMessage("Sign in first.");
    }

    [HumansFact]
    public async Task Draft_ServiceRefusal_AnswersInThePagesWords()
    {
        As(_member);

        var answer = await _tool.DraftAsync(Context(), ExpenseDraftAction.Create, account: 11111111);

        var refused = answer.Should().BeOfType<CallToolResult>().Subject;
        refused.IsError.Should().BeTrue();
        refused.Content.Should().ContainSingle().Which.Should().BeOfType<TextContentBlock>()
            .Which.Text.Should().Be(new System.Resources.ResourceManager(typeof(ExpensesResource))
                .GetString("Expenses_Validation_AccountNotFound", System.Globalization.CultureInfo.CurrentUICulture));
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(null, 5)]
    [InlineData("", 5)]
    [InlineData("Server", 0)]
    [InlineData("Server", 1_000_001)]
    public async Task Draft_LineOutsideTheFormsRules_Refused(string? description, int amount)
    {
        var report = await CreateAsync();

        var act = () => _tool.DraftAsync(Context(), ExpenseDraftAction.AddLine, report, description: description, amount: amount);

        (await act.Should().ThrowAsync<McpException>())
            .WithMessage("description: required, 500 characters at most. amount: 0.01 to 1000000.");
    }

    [HumansFact]
    public async Task Draft_EditLineWithOnlyDescription_KeepsAmount()
    {
        var report = await CreateAsync();
        var line = await AddLineAsync(report, "Hetzner", 38.31m);

        var saved = await DraftAsync(ExpenseDraftAction.EditLine, report, line: line, description: "Hetzner server, Jul 2026");

        saved.Should().BeOfType<MyExpenseReport>().Which.Lines.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Description = "Hetzner server, Jul 2026", Amount = "38.31" });
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Get_AnotherMembersReport_Missing(bool financeAdmin)
    {
        var theirs = await SeedAsync(Guid.NewGuid(), ExpenseReportStatus.Submitted);
        As(_member, financeAdmin);

        (await _tool.GetAsync(Context(), theirs.Report)).Should().BeNull();
    }

    [HumansFact]
    public async Task Get_OwnDraft_ShowsLinesWithFiles()
    {
        var mine = await SeedAsync(_member, ExpenseReportStatus.Draft);
        As(_member);

        var view = await _tool.GetAsync(Context(), mine.Report);

        view!.Lines.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = mine.Line,
            Type = ExpenseLineType.Receipt,
            Description = "Seeded",
            Amount = "10.00",
            File = "receipt.pdf",
            FileBytes = 1024L,
        });
        view.Page.Should().Be($"/Expenses/{mine.Report}");
    }

    [HumansFact]
    public async Task List_AsFinanceAdmin_OwnReportsOnly()
    {
        await SeedAsync(Guid.NewGuid(), ExpenseReportStatus.Submitted);
        var mine = await SeedAsync(_member, ExpenseReportStatus.Submitted);
        As(_member, financeAdmin: true);

        var listed = await _tool.ListAsync(Context());

        listed.Reports.Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new { Id = mine.Report, Status = ExpenseReportStatus.Submitted, Account = "Servers", Lines = 1 });
        listed.Accounts.Should().ContainSingle().Which.Account.Should().Be(Account);
    }

    /// <summary>The SDK must pass a refusal on as an error, not wrap it as a successful JSON answer.</summary>
    [HumansFact]
    public async Task Draft_ServiceRefusalThroughTheSdk_IsAnError()
    {
        As(_member);
        var tool = McpServerTool.Create(typeof(MyExpensesTool).GetMethod(nameof(MyExpensesTool.DraftAsync))!, _tool);
        var context = Context();
        context.Params = new CallToolRequestParams
        {
            Name = "my_expense_draft",
            Arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["action"] = JsonSerializer.SerializeToElement("create"),
                ["account"] = JsonSerializer.SerializeToElement(11111111),
            },
        };

        var result = await tool.InvokeAsync(context, CancellationToken.None);

        result.IsError.Should().BeTrue();
    }

    private void As(Guid userId, bool financeAdmin = false)
    {
        _caller.AsUser(userId);
        _roles.IsUserAdminAsync(userId, Arg.Any<CancellationToken>()).Returns(financeAdmin);
    }

    private RequestContext<CallToolRequestParams> Context() => new(
        Substitute.For<McpServer>(), new JsonRpcRequest { Method = RequestMethods.ToolsCall }, new CallToolRequestParams { Name = "test" })
    {
        User = _caller.UserId is { } id
            ? new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test"))
            : null,
    };

    private Task<object> DraftAsync(
        ExpenseDraftAction action, Guid report, Guid? line = null, string? subject = null, string? description = null,
        decimal? amount = null, Guid? upload = null) =>
        _tool.DraftAsync(Context(), action, report, subject: subject, line: line, description: description, amount: amount,
            upload: upload);

    private async Task<Guid> CreateAsync()
    {
        As(_member);
        var created = await _tool.DraftAsync(Context(), ExpenseDraftAction.Create, account: Account, subject: "Servers");
        return created.Should().BeOfType<MyExpenseReport>().Subject.Id;
    }

    private async Task<Guid> AddLineAsync(Guid report, string description, decimal amount)
    {
        var saved = await DraftAsync(ExpenseDraftAction.AddLine, report, description: description, amount: amount);
        return saved.Should().BeOfType<MyExpenseReport>().Subject.Lines.Single(l => string.Equals(l.Description, description, StringComparison.Ordinal)).Id;
    }

    private void Audited(string description) =>
        _ = _audit.Received(1).LogAsync(ExpensesAuditActions.ExpenseEditedThroughMcp, ExpensesAuditSubjectTypes.Report,
            Arg.Any<Guid>(), description, _member, AuditSubjectTypes.User);

    /// <summary>A report ready to submit: a subject and one receipt line with its file.</summary>
    private async Task<(Guid Report, Guid Line, ExpenseReport Stored)> SeedAsync(Guid submitter, ExpenseReportStatus status)
    {
        var at = Instant.FromUtc(2026, 12, 1, 0, 0);
        var attachment = new ExpenseAttachment
        {
            Id = Guid.NewGuid(),
            OriginalFileName = "receipt.pdf",
            Extension = ".pdf",
            ContentType = "application/pdf",
            SizeBytes = 1024,
            UploadedByUserId = submitter,
            UploadedAt = at,
        };
        var report = new ExpenseReport
        {
            Id = Guid.NewGuid(),
            SubmitterUserId = submitter,
            HoldedAccountNumber = Account,
            HoldedAccountId = "acc-servers",
            Status = status,
            Note = "Seeded",
            Total = 10m,
            CreatedAt = at,
            UpdatedAt = at,
            SubmittedAt = status == ExpenseReportStatus.Draft ? null : at,
        };
        var line = new ExpenseLine
        {
            Id = Guid.NewGuid(),
            ExpenseReportId = report.Id,
            Description = "Seeded",
            Amount = 10m,
            LineType = ExpenseLineType.Receipt,
            AttachmentId = attachment.Id,
            Attachment = attachment,
        };
        report.Lines.Add(line);
        await using var db = new ExpensesDbContext(_options);
        db.ExpenseReports.Add(report);
        await db.SaveChangesAsync();
        return (report.Id, line.Id, await StoredAsync(report.Id));
    }

    private async Task<ExpenseReport> StoredAsync(Guid id)
    {
        await using var db = new ExpensesDbContext(_options);
        return await db.ExpenseReports.AsNoTracking().Include(r => r.Lines).ThenInclude(l => l.Attachment).SingleAsync(r => r.Id == id);
    }

    /// <summary>The caller's staged uploads, as Backdoor would hold them.</summary>
    private sealed class Staging : IStagedUploads
    {
        private readonly Dictionary<Guid, StagedUpload> _waiting = [];

        public IReadOnlyCollection<Guid> Waiting => _waiting.Keys;

        public Guid Add(string fileName, string contentType = "application/pdf")
        {
            var upload = new StagedUpload(Guid.NewGuid(), fileName, contentType, [1, 2, 3]);
            _waiting[upload.Id] = upload;
            return upload.Id;
        }

        public Task<StagedUpload?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(_waiting.GetValueOrDefault(id));

        public Task DiscardAsync(Guid id, CancellationToken ct = default)
        {
            _waiting.Remove(id);
            return Task.CompletedTask;
        }
    }
}
