using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Primitives;
using System.Text.Encodings.Web;
using AwesomeAssertions;
using Humans.Base.ViewComponents;
using Humans.Base.Extensions;
using Humans.Budget.Controllers;
using Humans.Budget.Models;
using Humans.Budget.Contracts;
using Humans.Budget.Services;
using Humans.Finance.Contracts;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Humans.Budget.Tests;

public class BudgetSummaryViewTests
{
    [HumansTheory]
    [Xunit.MemberData(nameof(SupportedCultures.All), MemberType = typeof(SupportedCultures))]
    public async Task BreakdownPercentages_UiCulture_FormatsText(string language)
    {
        using var inputCulture = new CultureScope("en");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        var html = await RenderAsync("Summary", new BudgetSummaryViewModel
        {
            YearName = "2026",
            TotalIncome = 100,
            TotalExpenses = -100,
            IncomeSlices = [new BudgetSliceResult { Name = "Income", Amount = 10.5m, Percentage = 10.5m }],
            ExpenseSlices = [new BudgetSliceResult { Name = "Expense", Amount = 20.5m, Percentage = 20.5m }],
        });

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        var ui = CultureInfo.GetCultureInfo(language);
        html.Should().Contain($">{10.5m.ToString("N1", ui)}%</td>");
        html.Should().Contain($">{20.5m.ToString("N1", ui)}%</td>");
        html.Should().Contain("var incomeData = [10.5];");
        html.Should().Contain("var expenseData = [20.5];");
        CultureInfo.CurrentCulture.Name.Should().Be("en");
    }

    [HumansTheory]
    [Xunit.MemberData(nameof(SupportedCultures.All), MemberType = typeof(SupportedCultures))]
    public async Task CategoryUtilization_UiCulture_FormatsText(string language)
    {
        using var inputCulture = new CultureScope("en");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        var id = Guid.NewGuid();
        var model = new CategoryDetailViewModel
        {
            Category = new BudgetCategorySnapshot(id, Guid.NewGuid(), "Category", 100m,
                ExpenditureType.OpEx, null, 0, null,
                [new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Line", 1234m,
                    null, null, null, null, 0, false, false, 0)]),
            Teams = [],
        };

        var html = await RenderAsync("CategoryDetail", model);

        html.Should().Contain($">{HtmlEncoder.Default.Encode(1234m.ToString("N0", CultureInfo.GetCultureInfo(language)))}%</small>");
        html.Should().Contain("width: 100%");
        CultureInfo.CurrentCulture.Name.Should().Be("en");
    }

    [HumansTheory]
    [Xunit.InlineData(1000, 1030, "bg-success")]
    [Xunit.InlineData(1000, 500, "bg-secondary")]
    [Xunit.InlineData(1000, -1000, "bg-secondary")]
    [Xunit.InlineData(-1000, -1030, "bg-danger")]
    [Xunit.InlineData(-1000, -500, "bg-success")]
    public async Task CategoryUtilization_AmountSign_PicksBarColour(int allocated, int planned, string expected)
    {
        var html = await RenderAsync("CategoryDetail", new CategoryDetailViewModel
        {
            Category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", allocated,
                ExpenditureType.OpEx, null, 0, null,
                [new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Line", planned, null, null, null, null, 0, false, false, 0)]),
            Teams = [],
        });
        var document = await new HtmlParser().ParseDocumentAsync(html);

        document.QuerySelector(".progress-bar")!.ClassList.Should().Contain(expected);
    }

    [HumansTheory]
    [Xunit.InlineData(true)]
    [Xunit.InlineData(false)]
    public async Task CategoryDetail_EntryGuidance_FollowsEditRight(bool canEdit)
    {
        var html = await RenderAsync("CategoryDetail", new CategoryDetailViewModel
        {
            Category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", -100m,
                ExpenditureType.OpEx, null, 0, null, []),
            CanEdit = canEdit,
            Teams = [],
        });
        var document = await new HtmlParser().ParseDocumentAsync(html);

        (document.QuerySelector(".alert-warning") is not null).Should().Be(canEdit);
    }

    [HumansTheory]
    [Xunit.InlineData(100, "Income")]
    [Xunit.InlineData(-100, "Operating expenditure")]
    public async Task Index_CategoryType_NamesIncome(int allocated, string expected)
    {
        using var culture = new CultureScope("en");
        var document = await RenderIndexAsync(allocated, financeAdmin: false);

        document.QuerySelector("td[data-phone=key] .badge")!.TextContent.Trim().Should().Be(expected);
    }

    [HumansTheory]
    [Xunit.InlineData(false)]
    [Xunit.InlineData(true)]
    public async Task Index_YourDepartment_HiddenFromFinanceAdmin(bool financeAdmin)
    {
        using var culture = new CultureScope("en");
        var document = await RenderIndexAsync(-100, financeAdmin);

        document.QuerySelector("td[data-phone=primary]")!.TextContent
            .Contains("Your department", StringComparison.Ordinal).Should().Be(!financeAdmin);
    }

    [HumansFact]
    public async Task Index_RestrictedGroup_HidesIncomeFromEditor()
    {
        using var culture = new CultureScope("en");
        var document = await RenderIndexAsync(100, financeAdmin: false, restricted: true);

        document.Body!.TextContent.Should().NotContain("Income");
    }

    private static async Task<IHtmlDocument> RenderIndexAsync(
        decimal allocated, bool financeAdmin, bool restricted = false)
    {
        var yearId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var category = new BudgetCategoryDetail(Guid.NewGuid(), "Category", allocated, ExpenditureType.OpEx, teamId, 0, []);
        var html = await RenderAsync("Index", new DepartmentBudgetViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Active, false,
                [new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, restricted, true, false, null, [category])]),
            EditableTeamIds = [teamId],
            CategoryAccess = new Dictionary<Guid, (bool, bool)> { [category.Id] = (!restricted || financeAdmin, !restricted || financeAdmin) },
            IsFinanceAdmin = financeAdmin,
        });
        return await new HtmlParser().ParseDocumentAsync(html);
    }

    [HumansTheory]
    [Xunit.MemberData(nameof(SupportedCultures.All), MemberType = typeof(SupportedCultures))]
    public async Task DecimalForms_PostedValues_PreserveAmounts(string language)
    {
        using var culture = new CultureScope(language);
        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        var yearId = Guid.NewGuid();
        var category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 12.34m,
            ExpenditureType.OpEx, null, 0, null,
            [new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Line", -12.34m, null, null, null, null, 0, false, false, 0)]);
        var year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Draft, false,
        [
            new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, false, false, false, null, []),
            new BudgetGroupDetail(Guid.NewGuid(), yearId, "Tickets", 1, false, false, true,
                new TicketingProjectionSnapshot(null, null, 0, 12.34m, 12.34m, 0, 12.34m, 12.34m, 12.34m), []),
        ]);
        var pages = new (string Controller, string Page, object Model)[]
        {
            ("Budget", "CategoryDetail", new CategoryDetailViewModel { Category = category, CanEdit = true, Teams = [] }),
            ("BudgetAdmin", "CategoryDetail", category),
            ("BudgetAdmin", "YearDetail", new FinanceOverviewViewModel
            {
                Year = year, AllYears = [], IncomeSlices = [], ExpenseSlices = [],
            }),
        };
        var registrations = new ServiceCollection().AddLogging();
        registrations.AddControllers();
        using var services = registrations.BuildServiceProvider();
        var tested = 0;
        foreach (var (controller, page, model) in pages)
        {
            var html = await RenderAsync(page, model, controller);
            foreach (Match form in Regex.Matches(html, "<form\\b[^>]*>.*?</form>", RegexOptions.Singleline | RegexOptions.NonBacktracking))
            {
                var inputs = Regex.Matches(form.Value, "<input\\b[^>]*>", RegexOptions.NonBacktracking)
                    .Select(input => Regex.Matches(input.Value, "(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"", RegexOptions.NonBacktracking)
                        .ToDictionary(a => a.Groups["name"].Value, a => WebUtility.HtmlDecode(a.Groups["value"].Value), StringComparer.Ordinal))
                    .ToList();
                var fields = new Dictionary<string, StringValues>(StringComparer.Ordinal);
                foreach (var input in inputs.Where(i => i.ContainsKey("name")))
                {
                    var name = input["name"];
                    fields[name] = StringValues.Concat(fields.GetValueOrDefault(name), input.GetValueOrDefault("value", ""));
                }
                foreach (var input in inputs.Where(i => i.GetValueOrDefault("name") is "amount" or "allocatedAmount"
                    or "dailySalesRate" or "averageTicketPrice" or "stripeFeePercent" or "stripeFeeFixed" or "platformFeePercent"))
                {
                    var name = input["name"];
                    var value = input["value"];
                    var expected = name is "amount" && value.Length > 1 ? -12.34m : 12.34m;
                    if (!string.Equals(value, "0", StringComparison.Ordinal))
                        value.Should().Be(expected.ToString(CultureInfo.InvariantCulture), $"{controller}/{page}/{name} must render an HTML number in {language}");
                    fields[name] = string.Equals(value, "0", StringComparison.Ordinal) ? "12.34" : value;
                    var metadata = services.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(decimal));
                    var binder = services.GetRequiredService<IModelBinderFactory>().CreateBinder(new ModelBinderFactoryContext { Metadata = metadata });
                    var action = new ActionContext { HttpContext = new DefaultHttpContext { RequestServices = services } };
                    var binding = DefaultModelBindingContext.CreateBindingContext(action,
                        new FormValueProvider(BindingSource.Form, new FormCollection(fields), CultureInfo.CurrentCulture),
                        metadata, bindingInfo: null, modelName: name);
                    await binder.BindModelAsync(binding);
                    binding.Result.IsModelSet.Should().BeTrue();
                    binding.Result.Model.Should().Be(expected, $"{controller}/{page}/{name} must preserve the posted amount in {language}");
                    tested++;
                }
            }
        }
        tested.Should().Be(11);
    }

    [HumansFact]
    public async Task CategoryDetail_VatProjections_RenderOnBothPages()
    {
        using var culture = new CultureScope("en");
        var category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 12.34m,
            ExpenditureType.OpEx, null, 0, null,
            [new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Line", -12.34m, null, null, null,
                new NodaTime.LocalDate(2027, 3, 1), 21, false, false, 0)]);

        var member = await RenderAsync("CategoryDetail", new CategoryDetailViewModel { Category = category, Teams = [] });
        var admin = await RenderAsync("CategoryDetail", category, "BudgetAdmin");

        foreach (var html in new[] { member, admin })
        {
            var document = await new HtmlParser().ParseDocumentAsync(html);
            var vatHeader = document.QuerySelectorAll(".card-header")
                .Single(header => string.Equals(header.TextContent.Trim(), "VAT Projections", StringComparison.Ordinal));
            var vatTable = vatHeader.ParentElement!.QuerySelector("table.table-cards")!;
            vatTable.Should().NotBeNull();
            vatTable.QuerySelector("td[data-phone=primary]")!.TextContent.Trim().Should().Be("VAT on Line");
            vatTable.QuerySelectorAll("td[data-phone=key]").Select(cell => cell.TextContent.Trim())
                .Should().Contain(["+" + 2.14m.ToEuro(), "21%", "VAT Credit"]);
        }
    }

    public static readonly Xunit.TheoryData<decimal, decimal, string, string, bool> Balances = new()
    {
        { -14500m, -10915.50m, "Available", "3,584.50", false },
        { -62000m, -67950m, "Available", "-5,950.00", true },
        { -500m, -500m, "Available", "0.00", false },
        { 0m, -500m, "Available", "-500.00", true },
        { 0m, 500m, "Vs target", "500.00", false },
        { 24000m, 22550m, "Vs target", "-1,450.00", true },
        { 6000m, 6400m, "Vs target", "400.00", false },
    };

    [HumansTheory]
    [Xunit.MemberData(nameof(Balances))]
    public async Task Available_PlanOverBudget_IsNegative(
        decimal budget, decimal planned, string label, string expected, bool warns)
    {
        using var culture = new CultureScope("en");
        var category = Category("Gate", budget, planned);

        var index = await RenderDocumentAsync("Index", Department(Group("Departments", category)));
        var member = await RenderDocumentAsync("CategoryDetail", new CategoryDetailViewModel { Category = Snapshot(category), Teams = [] });
        var admin = await RenderDocumentAsync("CategoryDetail", Snapshot(category), "BudgetAdmin");

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        AvailableCells(index).Should().Equal((label, expected, warns));
        AvailableTile(index).Should().Be((label, expected, warns));
        AvailableTile(member).Should().Be((label, expected, warns));
        AvailableTile(admin).Should().Be((label, expected, warns));
    }

    [HumansFact]
    public async Task Index_MixedGroups_TotalAddsBalances()
    {
        using var culture = new CultureScope("en");

        var index = await RenderDocumentAsync("Index", Department(
            Group("Departments", Category("Gate", -14500m, -10915.50m), Category("Infrastructure", -62000m, -67950m)),
            Group("Other income", Category("Barrio contributions", 24000m, 22550m), Category("Bank fees", -300m, -200m))));

        AvailableTile(index).Should().Be(("Available", "-3,715.50", true));
        AvailableCells(index).Should().Equal(
            ("Available", "3,584.50", false), ("Available", "-5,950.00", true),
            ("Vs target", "-1,450.00", true), ("Vs target", "100.00", false));
        index.QuerySelectorAll(AvailableCell).Select(cell => cell.GetAttribute("data-sort-value"))
            .Should().Equal("3584.50", "-5950", "-1450", "100");
    }

    [HumansFact]
    public async Task AdminYear_Remaining_IsNegativeWhenOver()
    {
        using var culture = new CultureScope("en");
        var year = await RenderDocumentAsync("YearDetail", new FinanceOverviewViewModel
        {
            Year = Department(Group("Departments", Category("Gate", -14500m, -10915.50m), Category("Infrastructure", -62000m, -67950m))).Year,
            AllYears = [],
            IncomeSlices = [],
            ExpenseSlices = [],
        }, "BudgetAdmin");

        year.QuerySelectorAll(".accordion-button .budget-num:not(.text-danger)").Select(figure => figure.TextContent)
            .Should().Contain("3,584.50");
        year.QuerySelectorAll(".accordion-button .budget-num.text-danger").Select(figure => figure.TextContent)
            .Should().Equal("-2,365.50", "-5,950.00");
    }

    [HumansFact]
    public async Task AdminYear_GroupHolded_AddsCategories()
    {
        using var culture = new CultureScope("en");
        var gate = Category("Gate", -500m, -500m);
        var unbudgeted = Category("Signs", 0m, -100m);
        var page = await RenderDocumentAsync("YearDetail", new FinanceOverviewViewModel
        {
            Year = Department(Group("Departments", gate, unbudgeted)).Year,
            AllYears = [],
            IncomeSlices = [],
            ExpenseSlices = [],
            HoldedActualsByCategory = new Dictionary<Guid, CategoryActualRow>
            {
                [gate.Id] = new(gate.Id, 300m, []),
                [unbudgeted.Id] = new(unbudgeted.Id, 100m, []),
            },
        }, "BudgetAdmin");

        page.QuerySelectorAll(".accordion-button .budget-figure-holded").Select(figure => figure.TextContent)
            .Should().Equal("400.00", "300.00", "100.00");
    }

    [HumansFact]
    public async Task AdminPages_Reader_ShowNoEditControls()
    {
        var category = Category("Gate", -500m, -500m);
        var group = Group("Departments", category);
        var tickets = Group("Ticketing") with
        {
            IsTicketingGroup = true,
            TicketingProjection = new TicketingProjectionSnapshot(null, null, 0, 0, 0, 0, 0, 0, 0),
        };
        var year = Department(group, tickets).Year;
        var pages = new[]
        {
            await RenderAsync("CategoryDetail", Snapshot(category), "BudgetAdmin", manage: false),
            await RenderAsync("YearDetail", new FinanceOverviewViewModel
            {
                Year = year, AllYears = [], IncomeSlices = [], ExpenseSlices = [],
            }, "BudgetAdmin", manage: false),
            await RenderAsync("Admin", new BudgetYearsViewModel(
                [new BudgetYearSummarySnapshot(year.Id, "2027", "Budget", BudgetYearStatus.Active, false,
                    [new BudgetGroupSummarySnapshot(group.Id, group.Name, 0, false, false)])], []), "BudgetAdmin", manage: false),
        };

        foreach (var html in pages)
        {
            var document = await new HtmlParser().ParseDocumentAsync(html);
            document.QuerySelectorAll("button[type=submit], .fa-pen:not(a *), .card-footer, fieldset:not([disabled])").Should().BeEmpty();
            document.Body!.TextContent.Should().NotContain("Create New Budget Year");
        }
    }

    private static BudgetCategoryDetail Category(string name, decimal budget, decimal planned) =>
        new(Guid.NewGuid(), name, budget, ExpenditureType.OpEx, null, 0,
            [new BudgetLineItemDetail(Guid.NewGuid(), "Line", planned, null, null, null, 0, false, false, 0)]);

    private static BudgetCategorySnapshot Snapshot(BudgetCategoryDetail category) =>
        new(category.Id, Guid.NewGuid(), category.Name, category.AllocatedAmount, category.ExpenditureType, null, 0, null,
            [.. category.LineItems.Select(item => new BudgetCategoryLineItemSnapshot(
                item.Id, item.Description, item.Amount, null, null, null, null, 0, false, false, 0))]);

    private static BudgetGroupDetail Group(string name, params BudgetCategoryDetail[] categories) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 0, false, false, false, null, categories);

    private static DepartmentBudgetViewModel Department(params BudgetGroupDetail[] groups) => new()
    {
        Year = new BudgetYearDetail(Guid.NewGuid(), "2027", "Budget", BudgetYearStatus.Active, false, groups),
        EditableTeamIds = [],
        CategoryAccess = groups
            .SelectMany(group => group.Categories.Select(category => (category.Id, CanView: !group.IsRestricted)))
            .ToDictionary(category => category.Id, category => (category.CanView, false)),
    };

    private static async Task<IHtmlDocument> RenderDocumentAsync(string page, object model, string controller = "Budget") =>
        await new HtmlParser().ParseDocumentAsync(await RenderAsync(page, model, controller));

    private const string AvailableCell = "td[data-label='Available'], td[data-label='Vs target']";

    private static (string Label, string Text, bool Warns) AvailableTile(IHtmlDocument page)
    {
        var tile = page.QuerySelectorAll(".stats .stat").Last();
        var value = tile.QuerySelector(".value")!;
        return (tile.QuerySelector(".label")!.TextContent, value.TextContent.Trim(), value.ClassList.Contains("danger"));
    }

    private static IEnumerable<(string Label, string Text, bool Warns)> AvailableCells(IHtmlDocument page) =>
        page.QuerySelectorAll(AvailableCell).Select(cell =>
            (cell.GetAttribute("data-label")!, cell.TextContent.Trim(), cell.QuerySelector(".text-danger") is not null));

    [HumansFact]
    public async Task Index_PhoneCards_KeepCategoryActions()
    {
        using var culture = new CultureScope("en");
        var yearId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var category = new BudgetCategoryDetail(Guid.NewGuid(), "Infrastructure", -123456.78m,
            ExpenditureType.CapEx, teamId, 0, []);
        var group = new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, false, true, false, null, [category]);
        var html = await RenderAsync("Index", new DepartmentBudgetViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Active, false, [group]),
            EditableTeamIds = [teamId],
            CategoryAccess = new Dictionary<Guid, (bool, bool)> { [category.Id] = (true, true) },
        });
        var document = await new HtmlParser().ParseDocumentAsync(html);
        var table = document.QuerySelector("table")!;

        table.ClassList.Contains("table-cards").Should().BeTrue();
        table.QuerySelector("td[data-phone=primary] a")!.TextContent.Should().Be(category.Name);
        table.QuerySelector("td[data-phone=key] .badge")!.TextContent.Should().Contain("Capital expenditure");
        table.QuerySelector("td[data-phone=action] a")!.TextContent.Should().Contain("Manage");
    }

    [HumansTheory]
    [Xunit.InlineData(false, false)]
    [Xunit.InlineData(true, true)]
    public async Task Index_ViewableCategory_LinksName(bool restricted, bool financeAdmin)
    {
        var yearId = Guid.NewGuid();
        var category = new BudgetCategoryDetail(Guid.NewGuid(), "Infrastructure", 100m,
            ExpenditureType.CapEx, null, 0, []);
        var group = new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, restricted, false, false, null, [category]);
        var routes = new Dictionary<string, UrlActionContext>(StringComparer.Ordinal);
        var html = await RenderAsync("Index", new DepartmentBudgetViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Active, false, [group]),
            EditableTeamIds = [],
            CategoryAccess = new Dictionary<Guid, (bool, bool)> { [category.Id] = (true, financeAdmin) },
            IsFinanceAdmin = financeAdmin,
        }, routes: routes);
        var document = await new HtmlParser().ParseDocumentAsync(html);
        var nameLink = document.QuerySelector("td[data-phone=primary] a")!;

        nameLink.Should().NotBeNull();
        nameLink.TextContent.Should().Be(category.Name);
        AssertBudgetRoute(routes, nameLink.GetAttribute("href"), nameof(BudgetController.CategoryDetail), category.Id);
        AssertBudgetRoute(routes, document.QuerySelector("td[data-phone=action] a")!.GetAttribute("href"),
            nameof(BudgetController.CategoryDetail), category.Id);
    }

    [HumansTheory]
    [Xunit.InlineData(false, 3, 0)]
    [Xunit.InlineData(true, 6, 2)]
    public async Task Index_RestrictedCategory_HidesAmountsUnlessFinance(bool financeAdmin, int columns, int links)
    {
        var yearId = Guid.NewGuid();
        var category = new BudgetCategoryDetail(Guid.NewGuid(), "Restricted category", 100m,
            ExpenditureType.OpEx, null, 0, []);
        var group = new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, true, false, false, null, [category]);
        var html = await RenderAsync("Index", new DepartmentBudgetViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Active, false, [group]),
            EditableTeamIds = [],
            CategoryAccess = new Dictionary<Guid, (bool, bool)> { [category.Id] = (financeAdmin, financeAdmin) },
            IsFinanceAdmin = financeAdmin,
        });
        var document = await new HtmlParser().ParseDocumentAsync(html);
        var table = document.QuerySelector("table")!;

        table.QuerySelector("td[data-phone=primary]")!.TextContent.Should().Contain(category.Name);
        table.QuerySelectorAll("a").Length.Should().Be(links);
        table.QuerySelectorAll("thead tr > *").Length.Should().Be(columns);
        table.TextContent.Contains(100m.ToString("N2", CultureInfo.CurrentUICulture), StringComparison.Ordinal).Should().Be(financeAdmin);
        (document.QuerySelector(".card-header .text-nowrap") is not null).Should().Be(financeAdmin);
        document.QuerySelector(".stats")!.TextContent.Contains(100m.ToEuro(), StringComparison.Ordinal).Should().Be(financeAdmin);
    }

    [HumansFact]
    public async Task CategoryDetail_Editor_KeepsRowForms()
    {
        var item = new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Power", -12.34m,
            null, null, "Keep this note", new NodaTime.LocalDate(2027, 3, 1), 21, false, false, 0);
        var routes = new Dictionary<string, UrlActionContext>(StringComparer.Ordinal);
        var html = await RenderAsync("CategoryDetail", new CategoryDetailViewModel
        {
            Category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 100m,
                ExpenditureType.OpEx, null, 0, null, [item]),
            CanEdit = true,
            Teams = [],
        }, routes: routes);
        var document = await new HtmlParser().ParseDocumentAsync(html);
        var table = document.QuerySelector("table")!;
        table.Should().NotBeNull();
        table.ClassList.Contains("table-cards").Should().BeTrue();
        var update = table.QuerySelector("tr[data-table-detail] form")!;
        AssertBudgetRoute(routes, update.GetAttribute("action"), nameof(BudgetController.UpdateLineItem), item.Id);
        update.QuerySelector("input[name=description]")!.GetAttribute("value").Should().Be(item.Description);
        update.QuerySelector("input[name=amount]")!.GetAttribute("value").Should().Be("-12.34");
        update.QuerySelector("input[name=notes]")!.GetAttribute("value").Should().Be(item.Notes);
        update.QuerySelector("input[name=expectedDate]")!.GetAttribute("value").Should().Be("2027-03-01");
        update.QuerySelector("select[name=vatRate] option[selected]")!.GetAttribute("value").Should().Be("21");
        var delete = table.QuerySelector("td[data-phone=action] form")!;
        AssertBudgetRoute(routes, delete.GetAttribute("action"), nameof(BudgetController.DeleteLineItem), item.Id);
        foreach (var form in new[] { update, delete })
            form.QuerySelector("input[name=__RequestVerificationToken]").Should().NotBeNull();
    }

    [HumansFact]
    public async Task CategoryDetail_Reader_ShowsNoMutationControls()
    {
        var html = await RenderAsync("CategoryDetail", new CategoryDetailViewModel
        {
            Category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 100m,
                ExpenditureType.OpEx, null, 0, null,
                [new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Power", 25m, null, null, null, null, 0, false, false, 0)]),
            Teams = [],
        });
        var document = await new HtmlParser().ParseDocumentAsync(html);
        var table = document.QuerySelector("table")!;

        table.Should().NotBeNull();
        table.ClassList.Contains("table-cards").Should().BeTrue();
        table.QuerySelector("td[data-phone=primary]")!.TextContent.Should().Contain("Power");
        table.QuerySelectorAll("form, button[data-bs-toggle=collapse]").Should().BeEmpty();
    }

    [HumansFact]
    public async Task Index_GroupToggle_UsesNativeButton()
    {
        var yearId = Guid.NewGuid();
        var group = new BudgetGroupDetail(Guid.NewGuid(), yearId, "Group", 0, false, false, false, null, []);
        var html = await RenderAsync("Index", new DepartmentBudgetViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Active, false, [group]),
            EditableTeamIds = [],
            CategoryAccess = new Dictionary<Guid, (bool, bool)>(),
        });

        AssertToggle(html, $"group-{group.Id:N}", true);
    }

    [HumansFact]
    public async Task AdminCategory_EditToggle_UsesNativeButton()
    {
        var html = await RenderAsync("CategoryDetail", new BudgetCategorySnapshot(
            Guid.NewGuid(), Guid.NewGuid(), "Category", 100m, ExpenditureType.OpEx, null, 0, null, []), "BudgetAdmin");

        AssertToggle(html, "editCategory", false);
    }

    [HumansFact]
    public async Task AdminCategory_ClosedYear_ShowsReadOnlyDetails()
    {
        var year = new BudgetCategoryYearSnapshot(Guid.NewGuid(), "Closed budget", false)
        {
            Status = BudgetYearStatus.Closed,
        };
        var group = new BudgetCategoryGroupSnapshot(year.Id, "Group", false, false, year);
        var item = new BudgetCategoryLineItemSnapshot(Guid.NewGuid(), "Power", 25m,
            null, null, null, null, 0, false, false, 0);
        var category = new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 100m,
            ExpenditureType.OpEx, null, 0, group, [item]);

        var html = await RenderAsync("CategoryDetail", category, "BudgetAdmin");
        var document = await new HtmlParser().ParseDocumentAsync(html);

        document.QuerySelector("tbody")!.TextContent.Should().Contain(item.Description);
        document.QuerySelectorAll("form[method=post], button[data-bs-toggle=collapse]").Should().BeEmpty();
    }

    [HumansFact]
    public async Task AdminYear_ChartProjectionToggles_UseNativeButtons()
    {
        var yearId = Guid.NewGuid();
        var group = new BudgetGroupDetail(Guid.NewGuid(), yearId, "Tickets", 0, false, false, true,
            new TicketingProjectionSnapshot(null, null, 0, 0, 0, 0, 0, 0, 0), []);
        var html = await RenderAsync("YearDetail", new FinanceOverviewViewModel
        {
            Year = new BudgetYearDetail(yearId, "2027", "Budget", BudgetYearStatus.Draft, false, [group]),
            AllYears = [],
            IncomeSlices = [new BudgetSliceResult { Name = "Income", Amount = 100 }],
            ExpenseSlices = [],
        }, "BudgetAdmin");

        AssertToggle(html, "summaryCharts", false);
        AssertToggle(html, $"proj-{group.Id:N}", false);
    }

    private static void AssertToggle(string html, string target, bool expanded)
    {
        var document = new HtmlParser().ParseDocument(html);
        var toggle = document.QuerySelector($"[data-bs-target='#{target}']")!;
        toggle.TagName.Should().Be("BUTTON");
        toggle.GetAttribute("type").Should().Be("button");
        toggle.GetAttribute("aria-controls").Should().Be(target);
        toggle.GetAttribute("aria-expanded").Should().Be(expanded ? "true" : "false");
    }

    private static void AssertBudgetRoute(Dictionary<string, UrlActionContext> routes, string? url, string action, Guid id)
    {
        var route = routes.Should().ContainKey(url!).WhoseValue;
        route.Action.Should().Be(action);
        (route.Controller ?? "Budget").Should().Be("Budget");
        var routeId = new RouteValueDictionary(route.Values).GetValueOrDefault("id")?.ToString();
        routeId.Should().Be(id.ToString());
    }

    private static async Task<string> RenderAsync(string page, object model, string controller = "Budget",
        Dictionary<string, UrlActionContext>? routes = null, bool manage = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(BudgetSummaryViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<string>())
            .Returns(manage ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        builder.Services.AddSingleton(authorization);
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(BudgetResource).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly);
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns(call =>
        {
            if (routes is null)
                return "/";

            var fragment = "#" + routes.Count.ToString(CultureInfo.InvariantCulture);
            routes.Add(fragment, call.Arg<UrlActionContext>());
            return fragment;
        });
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, $"/Views/{controller}/{page}.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        var route = new RouteData();
        route.Values["controller"] = controller;
        route.Values["action"] = page;
        var action = new ActionContext(http, route, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary()) { Model = model };
        using var writer = new StringWriter();
        var context = new ViewContext(action, result.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions());

        await result.View!.RenderAsync(context);

        return writer.ToString();
    }
}
