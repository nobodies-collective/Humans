using System.Text.Encodings.Web;
using AwesomeAssertions;
using Humans.Base.ViewComponents;
using Humans.Base.Extensions;
using Humans.Store.Models;
using Humans.Store.Contracts;
using Humans.Store.Domain;
using Humans.Store.Services.Dtos;
using Humans.Audit.Contracts;
using Humans.Audit.ViewComponents;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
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
using NodaTime;
using NSubstitute;

namespace Humans.Store.Tests.Services;

public class StorePricesViewTests
{
    [HumansFact]
    public async Task VatBreakdowns_UseUiDecimalSeparator()
    {
        const string vat = "10,5";
        using var inputCulture = new CultureScope(CultureCatalog.DefaultCultureCode);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(CultureCatalog.CanonicalLegalCultureCode);
        var product = new ProductDto(Guid.NewGuid(), StoreTestEvents.Active.Id, "Ice", "", 100, 10.5m, null,
            new LocalDate(2026, 7, 1), true);
        var index = await RenderAsync("Index", new IndexViewModel { EventLabel = "2026", Catalog = [product] });

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        index.Should().Contain(HtmlEncoder.Default.Encode($" + {vat}% "));
        CultureInfo.CurrentCulture.Name.Should().Be("en");
    }

    [HumansFact]
    public async Task OrderPayments_MoneyBack_ShownAsReturnedOrRefunded()
    {
        using var culture = new CultureScope(CultureCatalog.DefaultCultureCode);
        var now = Instant.FromUtc(2026, 7, 1, 0, 0);
        OrderPaymentDto PaymentDto(decimal amount, PaymentMethod method) =>
            new(Guid.NewGuid(), amount, method, PaymentStatus.Paid, null, "ref", now, null);
        var order = new OrderDto(Guid.NewGuid(), Guid.NewGuid(), null, OrderCounterpartyType.Camp, "Camp", StoreTestEvents.Active.Id,
            OrderState.Open, null, null, null, null, null, null, [],
            [PaymentDto(130m, PaymentMethod.BankTransfer), PaymentDto(20m, PaymentMethod.DepositReturn), PaymentDto(-30m, PaymentMethod.Refund)],
            100m, 21m, 20m, 120m, 21m, now)
        { TotalDueEur = 141m };

        var html = await RenderAsync("Order", new OrderViewModel { Order = order });

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        html.Should().Contain(">Returned</span>").And.Contain(">Refunded</span>");
        html.Should().Contain(HtmlEncoder.Default.Encode("Order total (lines, VAT and deposits)"));
        html.Should().Contain(HtmlEncoder.Default.Encode(141m.ToEuro())).And.Contain(HtmlEncoder.Default.Encode(21m.ToEuro()));
    }

    [HumansTheory]
    [Xunit.InlineData("ES", false)]
    [Xunit.InlineData("SP", true)]
    [Xunit.InlineData(null, false)]
    public async Task OrderCountry_UnknownCode_ShownAsNeedingAPick(string? code, bool needsPick)
    {
        using var culture = new CultureScope(CultureCatalog.DefaultCultureCode);
        var order = new OrderDto(Guid.NewGuid(), Guid.NewGuid(), null, OrderCounterpartyType.Camp, "Camp", StoreTestEvents.Active.Id,
            OrderState.Open, null, null, null, code, null, null, [], [], 0, 0, 0, 0, 0, Instant.FromUtc(2026, 7, 1, 0, 0));

        var html = await RenderAsync("Order", new OrderViewModel { Order = order, CanEdit = true });

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        html.Contains("This is not a valid country", StringComparison.Ordinal).Should().Be(needsPick);
        html.Contains("<option value=\"\">SP</option>", StringComparison.Ordinal).Should().Be(needsPick);
        html.Contains("selected=\"selected\">Spain</option>", StringComparison.Ordinal)
            .Should().Be(string.Equals(code, "ES", StringComparison.Ordinal));
    }

    [HumansTheory]
    [Xunit.InlineData(OrderState.Open, "Open")]
    [Xunit.InlineData(OrderState.InvoiceIssued, "Invoice issued")]
    public async Task MemberOrderList_UsesExistingStateLabels(OrderState state, string label)
    {
        using var culture = new CultureScope(CultureCatalog.DefaultCultureCode);
        var campId = Guid.NewGuid();
        var order = new OrderDto(Guid.NewGuid(), campId, null, OrderCounterpartyType.Camp, "Camp", StoreTestEvents.Active.Id,
            state, null, null, null, null, null, null, [], [], 0, 0, 0, 0, 0, Instant.FromUtc(2026, 7, 1, 0, 0));
        var html = await RenderAsync("Index", new IndexViewModel
        {
            EventLabel = "2026",
            Counterparties = [new CounterpartyOrders(OrderCounterpartyType.Camp, campId, "Camp", [order])],
            CanManageByCounterparty = new Dictionary<Guid, bool> { [campId] = false },
        });

        html.Should().Contain($">{HtmlEncoder.Default.Encode(label)}</span>");
    }

    [HumansFact]
    public async Task OrderList_Balances_LargestFirstWithDirection()
    {
        using var culture = new CultureScope(CultureCatalog.DefaultCultureCode);
        CounterpartyOrders Camp(string name, decimal? balance, OrderState state = OrderState.Open)
        {
            var id = Guid.NewGuid();
            return new CounterpartyOrders(OrderCounterpartyType.Camp, id, name, balance is not { } eur ? [] :
                [new OrderDto(Guid.NewGuid(), id, null, OrderCounterpartyType.Camp, name, StoreTestEvents.Active.Id,
                    state, null, null, null, null, null, null, [], [], 0, 0, 0, 0, eur, Instant.FromUtc(2026, 7, 1, 0, 0))]);
        }
        CounterpartyOrders[] camps =
            [Camp("Unstarted", null), Camp("Invoiced", 0m, OrderState.InvoiceIssued), Camp("Empty", 0m), Camp("Owes", 20m), Camp("Overpaid", -30m)];

        var html = await RenderAsync("Index", new IndexViewModel
        {
            EventLabel = "2026",
            Counterparties = camps,
            CanManageByCounterparty = camps.ToDictionary(c => c.CounterpartyId, _ => true),
        });

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        var rows = html.Split("<tr").Where(row => row.Contains("data-phone=\"primary\"", StringComparison.Ordinal)).ToList();
        rows.Should().HaveCount(5);
        rows[0].Should().Contain("Overpaid").And.Contain("To refund").And.Contain(HtmlEncoder.Default.Encode((-30m).ToEuro()));
        rows[1].Should().Contain("Owes").And.Contain("To pay").And.Contain(HtmlEncoder.Default.Encode(20m.ToEuro()));
        // Only an order the service would delete offers it.
        rows[2].Should().Contain("Empty").And.Contain("Delete the order of Empty?").And.NotContain("To pay");
        rows[3].Should().Contain("Invoiced").And.NotContain("data-confirm");
        rows[4].Should().Contain("Unstarted").And.Contain("Start order");
    }

    [HumansFact]
    public async Task OrderHistory_UsesHostColumnLabels()
    {
        using var culture = new CultureScope(CultureCatalog.DefaultCultureCode);
        var now = Instant.FromUtc(2026, 7, 1, 0, 0);
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var line = new OrderLineDto(Guid.NewGuid(), productId, "Ice", 1,
            100, 0, null, 0, 100);
        var order = new OrderDto(orderId, Guid.NewGuid(), null, OrderCounterpartyType.Camp, "Camp", StoreTestEvents.Active.Id,
            OrderState.Open, null, null, null, null, null, null, [line], [], 100, 0, 0, 0, 100, now);
        var history = new AuditEntry(Guid.NewGuid(), now, new AuditActionDefinition(StoreAuditActions.StoreProductPriceChanged.Name, AuditKept.Forever),
            null, null, "Product", productId, null, null, null, null, null, null, null, "Price history fixture");

        var html = await RenderAsync("Order", new OrderViewModel { Order = order }, [history]);

        var table = html[html.LastIndexOf("<thead>", StringComparison.Ordinal)..];
        var headers = table[..table.IndexOf("</thead>", StringComparison.Ordinal)];
        foreach (var label in new[] { "Date", "Who", "Action", "Description" })
            headers.Should().Contain(HtmlEncoder.Default.Encode(label));
        html.Should().Contain("Order history").And.Contain("Price history fixture");
        // A lead's view never asks for the admin-only entries.
        await _lastAudit!.Received().GetFilteredAsync(Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
            Arg.Is<IReadOnlyList<string>?>(a => a != null && a.Contains(StoreAuditActions.StoreLineRemoved.Name)
                && !a.Contains(StoreAuditActions.StorePaymentDeleted.Name)),
            Arg.Any<int>(), true, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task AdminSummary_CampTotalsUseUiCultureLikeRows()
    {
        const string due = "2.469,00";
        const string paidAndBalance = "1.234,50";
        using var inputCulture = new CultureScope(CultureCatalog.DefaultCultureCode);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(CultureCatalog.CanonicalLegalCultureCode);
        var model = new SummaryDto(2026,
                [new OrderSummaryDto(Guid.NewGuid(), OrderCounterpartyType.Camp, "Camp",
                    OrderState.Open, 2469m, 1234.5m, 1234.5m),
                 new OrderSummaryDto(Guid.NewGuid(), OrderCounterpartyType.Team, "Team",
                    OrderState.Open, 9000m, 0m, 0m)], [], new CrossTabDto([], []));

        var html = await RenderAsync("Summary", new SummaryViewModel(model, []), viewPath: "/Views/StoreAdmin/Summary.cshtml");

        var footer = html[html.IndexOf("<tfoot", StringComparison.Ordinal)..];
        footer = footer[..footer.IndexOf("</tfoot>", StringComparison.Ordinal)];
        model.CampOrders.Should().ContainSingle();
        model.OrderTotalDueEur.Should().Be(11469m);
        model.CampTotalDueEur.Should().Be(2469m);
        model.CampPaymentsTotalEur.Should().Be(1234.5m);
        model.CampBalanceEur.Should().Be(1234.5m);
        footer.Should().Contain("1 camps");
        footer.Should().Contain(HtmlEncoder.Default.Encode(due));
        footer.Split(HtmlEncoder.Default.Encode(paidAndBalance)).Should().HaveCount(3);
        CultureInfo.CurrentCulture.Name.Should().Be("en");
    }

    [HumansTheory]
    [Xunit.InlineData((int)StripeReconciliationStatus.RecordedFailed, false, false)]
    [Xunit.InlineData((int)StripeReconciliationStatus.SettledInStripe, false, false)]
    [Xunit.InlineData((int)StripeReconciliationStatus.Unmatched, false, false)]
    [Xunit.InlineData((int)StripeReconciliationStatus.Recorded, true, false)]
    [Xunit.InlineData((int)StripeReconciliationStatus.Recorded, false, true)]
    public async Task Reconciliation_DoesNotClaimSuccessWhileDiscrepanciesRemain(
        int status, bool orphan, bool expectedSuccess)
    {
        var now = Instant.FromUtc(2026, 6, 4, 12, 0);
        var row = new StripeReconciliationRow(
            StripeRowKind.Payment, "pi", 100m, 100m, now, Guid.NewGuid(), (StripeReconciliationStatus)status)
        { OrderLabel = "Camp" };
        var report = new StripeReconciliationReport(true, true, true,
            orphan ? [row, row with { Reference = "pi_orphan", Status = StripeReconciliationStatus.NotInStripe }] : [row]);
        report.IsReconciled.Should().Be(expectedSuccess);

        var html = await RenderAsync("Payments", new PaymentsViewModel(report, PaymentsView.All), viewPath: "/Views/StoreAdmin/Payments.cshtml");

        html.Contains("Stripe and Humans agree", StringComparison.Ordinal).Should().Be(expectedSuccess);
    }

    [HumansTheory]
    [Xunit.InlineData(null)]
    [Xunit.InlineData(75900001)]
    [Xunit.InlineData(75999999)]
    public async Task AccountPicker_Choices_OrderedByNumber(int? selected)
    {
        var model = new AccountPickerModel("Income", "Income", "Income account", selected,
        [
            new AccountChoice(75900008, "Gas cylinders"),
            new AccountChoice(70500000, "Services"),
            new AccountChoice(75900001, "Ice"),
        ]);

        var html = await RenderAsync("_AccountPicker", model,
            viewPath: "/Views/StoreAdmin/_AccountPicker.cshtml");
        var options = System.Text.RegularExpressions.Regex.Matches(html, "<option value=\"(?<value>[^\"]*)\"(?<attributes>[^>]*)>",
            System.Text.RegularExpressions.RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        var values = options.Select(option => option.Groups["value"].Value).ToList();
        var expected = new List<string> { "" };
        if (selected == 75999999) expected.Add("75999999");
        expected.AddRange(["70500000", "75900001", "75900008"]);

        values.Should().Equal(expected);
        options.Where(option => option.Groups["attributes"].Value.Contains("selected", StringComparison.Ordinal))
            .Select(option => option.Groups["value"].Value)
            .Should().Equal(selected is null ? [] : [selected.Value.ToString(CultureInfo.InvariantCulture)]);
        html.Contains("no longer in the chart", StringComparison.Ordinal).Should().Be(selected == 75999999);
    }

    [HumansTheory]
    [Xunit.InlineData(null, "")]
    [Xunit.InlineData("gw-store", "Stripe - Barrio Store (44100003)")]
    [Xunit.InlineData("gw-gone", "Saved account, no longer in Holded")]
    public async Task StoreSettings_HoldedReadable_SelectsTheSavedGateway(string? saved, string selected)
    {
        var html = await RenderSettingsAsync(saved,
            [new GatewayChoice("gw-store", "Stripe - Barrio Store", 44100003), new GatewayChoice("gw-ice", "Stripe - Ice", null)]);

        var picked = System.Text.RegularExpressions.Regex.Match(html, "<option[^>]* selected=[^>]*>(?<label>[^<]*)<",
            System.Text.RegularExpressions.RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1)).Groups["label"].Value;
        picked.Should().Be(selected);
        html.Should().Contain(">Not set<").And.Contain(">Stripe - Ice<");
        html.Contains("is-invalid", StringComparison.Ordinal).Should().Be(string.Equals(saved, "gw-gone", StringComparison.Ordinal));
    }

    [HumansTheory]
    [Xunit.InlineData(null, "Not set")]
    [Xunit.InlineData("gw-store", "Saved, name not available")]
    public async Task StoreSettings_HoldedUnreadable_PostsTheSavedGateway(string? saved, string shown)
    {
        var html = await RenderSettingsAsync(saved, null);

        html.Should().Contain($">{shown}<").And.Contain("disabled").And.Contain("Saving keeps it as it is");
        var hidden = System.Text.RegularExpressions.Regex.Match(html, "<input type=\"hidden\" name=\"StripeGatewayTreasuryId\"[^>]*>",
            System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)).Value;
        hidden.Should().NotBeEmpty();
        hidden.Contains("value=\"gw-store\"", StringComparison.Ordinal).Should().Be(saved is not null);
    }

    private static Task<string> RenderSettingsAsync(string? saved, IReadOnlyList<GatewayChoice>? gateways) =>
        RenderAsync("StoreSettingsTab",
            new StoreSettingsViewModel { StripeGatewayTreasuryId = saved, SimplifiedInvoiceThresholdEur = 400m, Gateways = gateways },
            viewPath: "/Views/Shared/Components/StoreSettingsTab/Default.cshtml");

    private static IAuditViewerService? _lastAudit;

    private static async Task<string> RenderAsync(string page, object model, IReadOnlyList<AuditEntry>? history = null, string? viewPath = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(StorePricesViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        var audit = _lastAudit = Substitute.For<IAuditViewerService>();
        audit.GetFilteredAsync(Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
            Arg.Any<IReadOnlyList<string>?>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(history ?? []);
        builder.Services.AddSingleton(audit);
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<string>())
            .Returns(AuthorizationResult.Failed());
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(AuthorizationResult.Failed());
        builder.Services.AddSingleton(authorization);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(StoreResource).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly)
            .AddApplicationPart(typeof(AuditLogViewComponent).Assembly);
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns("/");
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, viewPath ?? $"/Views/Store/{page}.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var route = new RouteData();
        route.Values["controller"] = "Store";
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
