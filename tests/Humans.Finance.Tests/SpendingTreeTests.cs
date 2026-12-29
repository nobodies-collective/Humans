using System.Globalization;
using AwesomeAssertions;
using Humans.Budget.Contracts;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Humans.Pleo.Contracts;
using Humans.Store.Contracts;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Finance.Tests;

public class SpendingTreeTests
{
    private const int Year = 2026;
    private const int Cantina = 62900100;
    private const int Power = 62900101;
    private const int PowerTransfer = 62990001;
    private const int Rent = 62100000;
    private static readonly DateTimeZone Madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
    private static readonly LocalDate June = new(Year, 6, 1);
    private static readonly Guid CantinaCategory = Guid.NewGuid();
    private static readonly Guid CantinaTeam = Guid.NewGuid();

    private static readonly HoldedChartAccountInfo[] Chart =
    [
        Account(Cantina, "Departments / La Cantina"),
        Account(Power, "Departments /  Site / Power "),
        Account(PowerTransfer, "Services / Power"),
        Account(Rent, "Alquiler"),
    ];

    [HumansFact]
    public void Build_PathNames_NestAtAnyDepth()
    {
        var vm = Build(Sources(ledger: [.. Spend(1, Cantina, 10m), .. Spend(2, Power, 20m), .. Spend(3, Rent, 30m)]));

        vm.Rows.Select(r => r.Name).Should().Equal("Departments", "Other");
        vm.Rows[0].Children.Select(r => r.Name).Should().Equal("La Cantina", "Site");
        vm.Rows[0].Children[1].Children.Should().ContainSingle().Which.Account.Should().Be(Power);
        vm.Rows[1].Children.Should().ContainSingle().Which.Name.Should().Be("Alquiler");
    }

    [HumansFact]
    public void Build_StoreTransferLine_ShowsNoIds()
    {
        var lines = Spend(1, Cantina, 10m);
        lines[0] = lines[0] with { Description = "Store transfer 2026 2026-05 T0a P0b: La Cantina / Ice" };

        var vm = Build(Sources(ledger: lines));

        Row(vm, "Departments", "La Cantina").Lines.Should().ContainSingle()
            .Which.Description.Should().Be("Store transfer: La Cantina / Ice");
    }

    [HumansFact]
    public void Build_LineEndingInItsDate_DropsTheDate()
    {
        var lines = Spend(1, Cantina, 10m);
        lines[0] = lines[0] with { Description = "Compra, Bolts, 01/06/2026" };

        var vm = Build(Sources(ledger: lines));

        Row(vm, "Departments", "La Cantina").Lines.Single().Description.Should().Be("Compra, Bolts");
    }

    [HumansFact]
    public void Build_AccountDroppedByHolded_SaysSo()
    {
        const int dropped = 62900999;

        var vm = Build(Sources(ledger: [.. Spend(1, dropped, 10m)]));

        var row = vm.Rows.Single().Children.Single();
        row.Name.Should().Be("No longer in Holded");
        row.Account.Should().Be(dropped);
        row.Figures.Ledger.Should().Be(-10m);
    }

    [HumansFact]
    public void Build_BudgetYearWithNoPostings_IsOffered()
    {
        var sources = Sources() with
        {
            BudgetYears =
            [
                Budget(Year + 1, Category(CantinaCategory, "La Cantina", -1000m)),
                Budget(Year + 2) with { Status = BudgetYearStatus.Draft },
            ],
        };

        Build(sources).Years.Should().Equal(Year + 1, Year);
    }

    [HumansFact]
    public void Build_UncategorisedTeam_TakesItsIdleAccount()
    {
        var vm = Build(Sources(budget: Budget(), store: [Order(CantinaTeam, 50m, label: "La Cantina")]));

        var row = Row(vm, "Departments", "La Cantina");
        row.Account.Should().Be(Cantina);
        row.Figures.Store.Should().Be(-50m);
    }

    [HumansFact]
    public void Build_SiblingsDifferingInPunctuation_GetDistinctIds()
    {
        var vm = Build(Sources(ledger: [.. Spend(1, Cantina, 10m), .. Spend(2, Power, 20m)]) with
        {
            Chart = [Account(Cantina, "Departments / Site Power / A"), Account(Power, "Departments / Site-Power / B")],
        });

        vm.Rows.Single().Children.Select(r => r.Id).Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [HumansFact]
    public void Build_Measures_SumUpTheTree()
    {
        var vm = Build(Sources(ledger: [.. Spend(1, Cantina, 10m), .. Spend(2, Power, 20m)]));

        var departments = vm.Rows.Single();
        departments.Figures.Ledger.Should().Be(-30m);
        departments.Leaves.Should().Be(2);
        departments.Children.Single(r => string.Equals(r.Name, "Site", StringComparison.Ordinal)).Figures.Ledger.Should().Be(-20m);
        vm.Total.Ledger.Should().Be(-30m);
    }

    [HumansFact]
    public void Build_LedgerTotal_EqualsIncomeStatementExpenses()
    {
        var start = new LocalDate(Year, 1, 1);
        var end = new LocalDate(Year, 12, 31);
        HoldedLedgerLineInfo[] journal =
        [
            .. Entry(1, start, "opening", (57200001, 1000m), (10100000, -1000m)),
            .. Spend(2, Cantina, 40m),
            .. Spend(3, Rent, 25m),
            .. Entry(4, June, "refund", (57200001, 5m), (Rent, -5m)),
            .. Entry(5, end, "regularización", (Cantina, -40m), (Rent, -20m), (12900000, 60m)),
            .. Spend(6, Cantina, 7m, new LocalDate(Year - 1, 6, 1)),
        ];
        var statement = StatementLedger.Build(journal, Chart.ToDictionary(a => a.Number), Madrid, start, end,
            StatementMode.Standard, StatementReport.Income);

        var vm = Build(Sources(ledger: journal));

        vm.Total.Ledger.Should().Be(statement.Rows.Single(r => string.Equals(r.Label, "Expenses", StringComparison.Ordinal)).Amount).And.Be(-60m);
        vm.Years.Should().Equal(Year, Year - 1);
    }

    [HumansTheory]
    [InlineData(100, 900, 0)]
    [InlineData(1200, -200, 1)]
    public void Build_Left_IsActualPlusStorePlusCommittedLessBudget(int spent, int left, int over)
    {
        var vm = Build(Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m)),
            docs: [Doc(spent, CantinaCategory)]));

        var row = vm.Rows.Single().Children.Single();
        row.Figures.Budget.Should().Be(-1000m);
        row.Figures.Actual.Should().Be(-spent);
        row.Figures.Left.Should().Be(left);
        vm.OverBudget.Should().Be(over);
    }

    [HumansFact]
    public void Build_StoreTake_ReducesLeftWithCommitted()
    {
        var vm = Build(Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m, CantinaTeam)),
            docs: [Doc(100m, CantinaCategory)], store: [Order(CantinaTeam, 50m)], cards: [Card(Cantina, -25m)]));

        var row = vm.Rows.Single(r => string.Equals(r.Name, "Departments", StringComparison.Ordinal)).Children.Single();
        row.Figures.Committed.Should().Be(-25m);
        row.CardEntries.Should().Be(1);
        row.Figures.Left.Should().Be(825m);
    }

    [HumansFact]
    public void Build_UnmappedAccount_HasLedgerButNoBudgetOrLeft()
    {
        var vm = Build(Sources(budget: Budget(), ledger: [.. Spend(1, Rent, 30m)]));

        var row = vm.Rows.Single().Children.Single();
        row.Figures.Ledger.Should().Be(-30m);
        row.Figures.Budget.Should().BeNull();
        row.Figures.Left.Should().BeNull();
    }

    [HumansFact]
    public void Build_CategoryWithoutAccount_IsListedWithItsBudget()
    {
        var vm = Build(Sources(budget: Budget(
            Category(Guid.NewGuid(), "Decor", -500m), Category(Guid.NewGuid(), "Ticket sales", 900m))));

        var row = vm.Rows.Should().ContainSingle().Which.Children.Should().ContainSingle().Subject;
        row.Name.Should().Be("Decor");
        row.Account.Should().BeNull();
        row.Figures.Budget.Should().Be(-500m);
        row.Figures.Left.Should().Be(500m);
    }

    [HumansFact]
    public void Build_IncomeCategoryOnAnExpenseAccount_IsNotSpending()
    {
        var vm = Build(Sources(budget: Budget(Category(CantinaCategory, "Contributions", 900m))));

        vm.Rows.Should().BeEmpty();
        vm.OverBudget.Should().Be(0);
    }

    [HumansFact]
    public void Build_Store_NetsToZero()
    {
        var vm = Build(Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m, CantinaTeam)),
            store: [Order(CantinaTeam, 50m), Order(Guid.NewGuid(), 10m, transfer: null)]));

        Row(vm, "Departments", "La Cantina").Figures.Store.Should().Be(-50m);
        Row(vm, "Services", "Power").Figures.Store.Should().Be(50m);
        Row(vm, "Departments", "Team").Figures.Store.Should().Be(-10m);
        Row(vm, "Other", "Generator").Figures.Store.Should().Be(10m);
        vm.Total.Store.Should().Be(0m);
    }

    [HumansFact]
    public void Build_YearOtherThanActive_UsesItsOwnBudget()
    {
        var old = Guid.NewGuid();
        var last = Budget(Year - 1, Category(old, "La Cantina", -800m, CantinaTeam));
        var sources = Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m, CantinaTeam)),
            store: [Order(CantinaTeam, 50m, year: Year - 1)]) with
        {
            Map = [.. Map(), new() { BudgetCategoryId = old, HoldedAccountNumber = Power }],
        };

        var vm = Build(sources with { BudgetYears = [.. sources.BudgetYears, last] }, Year - 1);

        vm.BudgetYearId.Should().Be(last.Id);
        var row = Row(vm, "Departments", "Site").Children.Single();
        row.Figures.Budget.Should().Be(-800m);
        row.Figures.Store.Should().Be(-50m);
        row.Figures.Left.Should().Be(750m);
    }

    [HumansFact]
    public void Build_AccountOfAnotherYearsBudget_NamesThatYear()
    {
        var old = Guid.NewGuid();
        var sources = Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m)),
            ledger: [.. Spend(1, Power, 10m), .. Spend(2, Rent, 10m)]) with
        {
            Map = [.. Map(), new() { BudgetCategoryId = old, HoldedAccountNumber = Power }],
        };

        var vm = Build(sources with
        {
            BudgetYears = [.. sources.BudgetYears, Budget(Year - 1, Category(old, "Power", -500m))],
        });

        Row(vm, "Departments", "Site").Children.Single().OtherBudgetYear.Should().Be("2025");
        Row(vm, "Other", "Alquiler").OtherBudgetYear.Should().BeNull();
        Row(vm, "Departments", "La Cantina").OtherBudgetYear.Should().BeNull();
    }

    [HumansFact]
    public async Task LoadBudgetYears_AnotherYearsCategory_LoadsItOnce()
    {
        Guid old = Guid.NewGuid(), older = Guid.NewGuid();
        var active = Budget(Category(CantinaCategory, "La Cantina", -1000m));
        var last = Budget(Year - 1, Category(old, "Power", -500m), Category(older, "Rent", -100m));
        var budget = Substitute.For<IBudgetService>();
        budget.GetActiveYearAsync(Arg.Any<CancellationToken>()).Returns(active);
        budget.GetCategoryByIdAsync(old, Arg.Any<CancellationToken>()).Returns(new BudgetCategorySnapshot(old, Guid.Empty,
            "Power", -500m, default, null, 0, new BudgetCategoryGroupSnapshot(last.Id, "Departments", false, false, null), []));
        budget.GetYearByIdAsync(last.Id, Arg.Any<CancellationToken>()).Returns(last);
        HoldedCategoryMap[] map =
        [
            .. Map(), new() { BudgetCategoryId = old }, new() { BudgetCategoryId = older },
            new() { BudgetCategoryId = Guid.NewGuid() },
        ];

        var years = await SpendingService.LoadBudgetYearsAsync(budget, map);

        years.Should().Equal(active, last);
        await budget.Received(1).GetYearByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public void Build_NoBudgetYear_LeavesLeftEmpty()
    {
        var vm = Build(Sources(budget: Budget(Category(CantinaCategory, "La Cantina", -1000m, CantinaTeam)),
            ledger: [.. Spend(1, Cantina, 10m, new LocalDate(Year - 1, 6, 1))],
            docs: [Doc(100m, CantinaCategory, new LocalDate(Year - 1, 6, 1))],
            store: [Order(CantinaTeam, 50m, year: Year - 1, label: "La Cantina")]), Year - 1);

        vm.BudgetYearId.Should().BeNull();
        var row = Row(vm, "Departments", "La Cantina");
        row.Account.Should().Be(Cantina);
        row.Figures.Should().Be(new SpendingFigures(null, -100m, -50m, 0m, null, -10m));
    }

    [HumansFact]
    public void Build_UnreadableSource_IsNotZero()
    {
        var vm = Build(new SpendingSources(null, Chart, [Budget(Category(CantinaCategory, "La Cantina", -1000m))],
            Map(), [], null, null, null));

        var row = Row(vm, "Departments", "La Cantina");
        row.Figures.Should().Be(new SpendingFigures(-1000m, null, null, null, null, null));
        vm.Total.Should().Be(row.Figures);
        vm.LedgerRead.Should().BeFalse();
        vm.UnmatchedCount.Should().BeNull();
    }

    private static SpendingVm Build(SpendingSources sources, int year = Year) =>
        SpendingTree.Build(sources, year, Year, Madrid);

    private static SpendingRow Row(SpendingVm vm, string group, string name) =>
        vm.Rows.Single(r => string.Equals(r.Name, group, StringComparison.Ordinal))
            .Children.Single(r => string.Equals(r.Name, name, StringComparison.Ordinal));

    private static SpendingSources Sources(
        HoldedLedgerLineInfo[]? ledger = null, BudgetYearDetail? budget = null, AttributedDoc[]? docs = null,
        AccountingOrderLineDto[]? store = null, PleoSpendRow[]? cards = null) =>
        new(ledger ?? [], Chart, budget is null ? [] : [budget], Map(), [], docs ?? [], store ?? [], cards ?? []);

    private static HoldedCategoryMap[] Map() =>
        [new() { BudgetCategoryId = CantinaCategory, HoldedAccountNumber = Cantina }];

    private static HoldedChartAccountInfo Account(int number, string name) => new(number, name, null, false, 0m);

    private static BudgetYearDetail Budget(params BudgetCategoryDetail[] categories) => Budget(Year, categories);

    private static BudgetYearDetail Budget(int year, params BudgetCategoryDetail[] categories) => new(
        Guid.NewGuid(), year.ToString(CultureInfo.InvariantCulture), "Event", BudgetYearStatus.Active, false,
        [new BudgetGroupDetail(Guid.NewGuid(), Guid.NewGuid(), "Departments", 0, false, true, false, null, categories)]);

    private static BudgetCategoryDetail Category(Guid id, string name, decimal amount, Guid? team = null) =>
        new(id, name, amount, default, team, 0, []);

    private static AttributedDoc Doc(decimal total, Guid category, LocalDate? date = null) => new(
        new HoldedPurchaseDocInfo("doc", "F-1", "Supplier", null, null, date ?? June, total, true, null, [], null, ""),
        new HoldedMatchResult(category));

    private static AccountingOrderLineDto Order(Guid team, decimal net, int? transfer = PowerTransfer, int year = Year,
        string label = "Team") =>
        new(year, Guid.NewGuid(), OrderCounterpartyType.Team, team, label, null, null, null, OrderState.Open, null,
            Guid.NewGuid(), Guid.NewGuid(), "Generator", null, null, transfer, 1, net, net, 0m, net, net, 0m, 0m,
            Instant.FromUtc(year, 6, 1, 12, 0));

    private static PleoSpendRow Card(int account, decimal amount) => new(
        new PleoEntryInfo("p1", null, "COMPLETED", Instant.FromUtc(Year, 6, 1, 12, 0), amount, null, null, null, false),
        June, PleoSpendState.Ready, account, null);

    private static HoldedLedgerLineInfo[] Spend(int number, int account, decimal amount, LocalDate? date = null) =>
        Entry(number, date ?? June, "purchase", (account, amount), (40000000, -amount));

    private static HoldedLedgerLineInfo[] Entry(
        int number, LocalDate date, string type, params (int Account, decimal DebitLessCredit)[] postings) =>
        [.. postings.Select((p, line) => new HoldedLedgerLineInfo(number, line, p.Account,
            Madrid.AtStartOfDay(date).ToInstant(), type, null,
            Math.Max(0m, p.DebitLessCredit), Math.Max(0m, -p.DebitLessCredit)))];
}
