using System.Globalization;
using Humans.Base.Demo;
using Humans.Base.Interfaces;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Holded.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Finance.Services.Demo;

/// <summary>
/// What Finance itself keeps: four managed expense accounts (one retired); an account for every budget category of the
/// active year but the last two, plus one whose category is gone; bank details for eight cast members; four payout
/// files that between them show every transfer state; a manual to-do list; and six weeks of the difference chart.
/// </summary>
/// <remarks>
/// Holded has no test company: every key reaches the real books. So the story makes nothing on a host with a Holded
/// key. It binds no member to a creditor account either: with no Holded contact list the binding shows nowhere, and
/// that member's data export stops. The screens that read Holded's, Stripe's or Pleo's copies stay empty.
/// </remarks>
internal sealed class FinanceDemoStory(
    FinanceSeeding seeding,
    IFinanceAdminService admin,
    IFinanceService finance,
    IFinanceWrite write,
    IHoldedService holded,
    IUserService users,
    IOrgTimeZone orgTimeZone,
    IClock clock) : IDemoStory
{
    private const string AccountKeyPrefix = "finance:account:";
    private const string MapKeyPrefix = "finance:map:";
    private const string IbanKeyPrefix = "finance:iban:";
    private const string PayoutKeyPrefix = "finance:payout:";
    private const string TodoKeyPrefix = "finance:todo:";
    private const string ChartKey = "finance:differences";

    // Far above the block real accounts are numbered from, and still in the expense group.
    private const int FirstMappedAccount = 62999101;
    private const int OrphanAccount = 62999901;

    private const int CategoriesLeftUnmapped = 2;

    private static readonly DemoStoryKey StoryKey = new("finance");

    private static readonly IReadOnlyList<(int Number, string Label, bool IsActive)> Accounts =
    [
        (62999001, "Low income travel support", true),
        (62999002, "Art grants", true),
        (62999003, "Workgroups / Welcome guide", true),
        (62999004, "Old workshop rent", false),
    ];

    // Cast numbers with the example IBANs their countries publish: valid checksums, nobody's account. The Expenses
    // story gives humans 31 to 38 theirs.
    private static readonly IReadOnlyList<(int Human, string Iban)> Payees =
    [
        (41, "ES9121000418450200051332"),
        (42, "DE89370400440532013000"),
        (43, "FR1420041010050500013M02606"),
        (44, "NL91ABNA0417164300"),
        (46, "IT60X0542811101000000123456"),
        (47, "PT50000201231234567890154"),
        (48, "BE68539007547034"),
        (49, "GB29NWBK60161331926819"),
    ];

    public DemoStoryKey Key => StoryKey;

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (holded.IsConfigured)
        {
            world.Report("finance: this host has a Holded key, and Holded has no test company, so no demo money.");
            return;
        }

        await TellAccountsAsync(world, ct);
        await TellPayoutsAsync(world, await TellBankDetailsAsync(world, ct), ct);
        await TellTodoAsync(world, ct);
        world.Report("finance: expense accounts, bank details, payout files and the to-do list. "
                     + "Screens that read Holded, Stripe or Pleo stay empty without a sync.");
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, itemId) in await world.MadeAsync(TodoKeyPrefix, ct))
        {
            await seeding.CompleteTodoItemAsync(itemId, world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
        foreach (var (key, fileId) in await world.MadeAsync(PayoutKeyPrefix, ct))
        {
            await seeding.WithdrawOpenTransfersAsync(fileId, world.ActorUserId, ct);
            await world.MarkLeftBehindAsync(key, "a payout file is kept as sent", ct);
        }
        foreach (var (key, userId) in await world.MadeAsync(IbanKeyPrefix, ct))
        {
            await write.SetIbanAsync(userId, null, ct);
            await world.MarkRetiredAsync(key, ct);
        }
        var accounts = await world.MadeAsync(AccountKeyPrefix, ct);
        foreach (var (number, _, _) in Accounts.Where(a => accounts.ContainsKey(AccountKey(a.Number))))
        {
            await write.SetExpenseAccountActiveAsync(number, false, ct);
            await world.MarkRetiredAsync(AccountKey(number), ct);
        }
        foreach (var (key, _) in await world.MadeAsync(MapKeyPrefix, ct))
            await world.MarkLeftBehindAsync(key, "Finance never removes a category's account", ct);
        foreach (var (key, _) in await world.MadeAsync(ChartKey, ct))
            await world.MarkLeftBehindAsync(key, "a recorded day stays on the chart", ct);
    }

    private async Task TellAccountsAsync(IDemoWorld world, CancellationToken ct)
    {
        var stored = (await finance.ListExpenseAccountsAsync(activeOnly: false, ct)).Select(a => a.AccountNum).ToHashSet();
        foreach (var (number, label, isActive) in Accounts)
            await world.EnsureAsync(
                AccountKey(number),
                (_, _) => Task.FromResult(stored.Contains(number)),
                (id, token) => seeding.SaveManagedAccountAsync(id, number, label, isActive, world.ActorUserId, token),
                ct);

        // The plan lists every category in one order, so the same two stay "to add" on every run.
        var plan = await admin.GetProvisioningPlanAsync(FirstMappedAccount, ct);
        var categories = plan.Rows.Where(r => !IsOrphan(r)).SkipLast(CategoriesLeftUnmapped).ToList();
        foreach (var row in categories.Where(r => r.ExistingAccountNum is null or >= FirstMappedAccount))
            await world.EnsureAsync(
                MapKeyPrefix + row.BudgetCategoryId,
                (id, token) => seeding.IsMappedAsync(id, token),
                async (_, token) =>
                {
                    if (row.ProposedAccountNum is { } number)
                        await seeding.MapCategoryAsync(row.BudgetCategoryId, number, row.Tag, world.ActorUserId, token);
                    return row.BudgetCategoryId;
                },
                ct);
        if (categories.Count == 0)
            world.Report("finance: no active budget year, so no budget category has an account yet. Top up once there is one.");

        await world.EnsureAsync(
            MapKeyPrefix + "gone",
            (id, token) => seeding.IsMappedAsync(id, token),
            async (id, token) =>
            {
                await seeding.MapCategoryAsync(id, OrphanAccount, "demo-old-stage", world.ActorUserId, token);
                return id;
            },
            ct);
    }

    private static string AccountKey(int number) =>
        AccountKeyPrefix + number.ToString(CultureInfo.InvariantCulture);

    private static bool IsOrphan(HoldedProvisioningRow row) =>
        string.Equals(row.State, "Orphan", StringComparison.Ordinal);

    private async Task<IReadOnlyList<Payee>> TellBankDetailsAsync(IDemoWorld world, CancellationToken ct)
    {
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var infos = await users.GetUserInfosAsync(crowd.Values, ct);
        var payees = new List<Payee>();
        foreach (var (human, iban) in Payees)
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(human), out var userId)
                || !infos.TryGetValue(userId, out var info)
                || string.IsNullOrWhiteSpace(info.FullName))
                continue;
            await world.EnsureAsync(
                IbanKeyPrefix + human.ToString(CultureInfo.InvariantCulture),
                async (id, token) => await finance.GetIbanAsync(id, token) is not null,
                async (_, token) =>
                {
                    await write.SetIbanAsync(userId, iban, token);
                    return userId;
                },
                ct);
            payees.Add(new Payee(userId, info.FullName, iban, 41999000 + human));
        }
        return payees;
    }

    /// <summary>Oldest first: all booked; booked with two reconciles still open and one transfer withdrawn; cancelled
    /// whole; and one waiting for its bank lines, with one booking that stopped half way.</summary>
    private async Task TellPayoutsAsync(IDemoWorld world, IReadOnlyList<Payee> payees, CancellationToken ct)
    {
        if (payees.Count < Payees.Count)
        {
            world.Report("finance: some of the cast is missing, so no payout files.");
            return;
        }

        var now = clock.GetCurrentInstant();
        Instant Ago(int days, int hours = 0) => now - Duration.FromDays(days) + Duration.FromHours(hours);

        await PayoutAsync("booked", Ago(64),
        [
            Pay(0, 48.20m) with { BookedAt = Ago(62), ReconciledAt = Ago(62), PaymentRefs = "demo-payment-1" },
            Pay(1, 126.00m) with { BookedAt = Ago(62), ReconciledAt = Ago(62), PaymentRefs = "demo-payment-2" },
            Pay(2, 31.75m) with { BookedAt = Ago(61), BookedBySweep = true, ReconciledAt = Ago(61), PaymentRefs = "demo-payment-3" },
        ]);
        await PayoutAsync("reconciling", Ago(27),
        [
            Pay(3, 210.00m) with { BookedAt = Ago(25), ReconciledAt = Ago(25), PaymentRefs = "demo-payment-4" },
            Pay(4, 88.30m) with { BookedAt = Ago(25), PaymentRefs = "demo-payment-5" },
            Pay(5, 150.00m) with { BookedAt = Ago(24), PaymentRefs = "demo-payment-6,entry:30.00" },
            Pay(6, 64.90m) with { WithdrawnAt = Ago(25) },
        ]);
        await PayoutAsync("cancelled", Ago(12),
        [
            Pay(6, 64.90m) with { WithdrawnAt = Ago(12, hours: 3) },
            Pay(7, 39.50m) with { WithdrawnAt = Ago(12, hours: 3) },
        ]);
        await PayoutAsync("open", Ago(1),
        [
            Pay(6, 64.90m),
            Pay(0, 72.15m),
            Pay(2, 118.45m) with { PaymentRefs = "demo-payment-7" },
            Pay(1, 20.00m),
        ]);

        DemoTransfer Pay(int index, decimal amount) =>
            new(payees[index].UserId, payees[index].Name, payees[index].Iban, payees[index].AccountNum, amount);

        Task PayoutAsync(string slug, Instant generatedAt, IReadOnlyList<DemoTransfer> transfers) =>
            world.EnsureAsync(
                PayoutKeyPrefix + slug,
                async (id, token) => (await seeding.GetPayoutAsync(id, token)).Count > 0,
                async (id, token) =>
                {
                    await seeding.AddPayoutAsync(id, generatedAt, transfers, world.ActorUserId, token);
                    return id;
                },
                ct);
    }

    private async Task TellTodoAsync(IDemoWorld world, CancellationToken ct)
    {
        var now = clock.GetCurrentInstant();
        IReadOnlyList<(string Slug, string Text, decimal? Amount, int DaysOld)> items =
        [
            ("deposit", "Get the deposit back for the generator hire", 450.00m, 38),
            ("invoice", "Ask Ferretería Ejemplo for a corrected invoice, wrong tax number", 183.40m, 16),
            ("signatures", "Add the new treasurer to the bank account", null, 9),
            ("receipt", "Find the receipt for the first-aid supplies", 27.95m, 2),
        ];
        foreach (var item in items)
            await world.EnsureAsync(
                TodoKeyPrefix + item.Slug,
                (id, token) => seeding.IsTodoItemOpenAsync(id, token),
                async (id, token) =>
                {
                    await seeding.AddTodoItemAsync(
                        id, item.Text, item.Amount, now - Duration.FromDays(item.DaysOld), world.ActorUserId, token);
                    return id;
                },
                ct);

        // A host with recorded days keeps its own chart.
        if ((await world.MadeAsync(ChartKey, ct)).Count == 0 && await seeding.HasDifferencesAsync(ct))
            return;
        await world.EnsureAsync(
            ChartKey,
            (_, token) => seeding.HasDifferencesAsync(token),
            async (id, token) =>
            {
                await seeding.AddDifferencesAsync(Chart(now.InZone(orgTimeZone.Zone).Date), token);
                return id;
            },
            ct);
    }

    /// <summary>The difference falls each time a batch of items is settled, and rises once when new spend arrives.</summary>
    private static IReadOnlyList<DailyAccountDifferenceVm> Chart(LocalDate today)
    {
        (int DaysAgo, decimal Difference)[] steps =
            [(42, 4812.40m), (35, 3950.15m), (27, 2210.60m), (20, 2874.05m), (13, 1460.90m), (6, 645.20m), (2, 312.55m)];
        return
        [
            .. Enumerable.Range(1, 42).Reverse().Select(ago => new DailyAccountDifferenceVm(
                today.PlusDays(-ago), steps.Last(s => s.DaysAgo >= ago).Difference)),
        ];
    }

    private sealed record Payee(Guid UserId, string Name, string Iban, int AccountNum);
}
