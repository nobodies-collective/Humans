using Humans.Base.Constants;
using Humans.Base.Hosting;
using Humans.Base.Interfaces;
using Humans.Base.Models.Tables;
using Humans.Finance.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Authorization;
using Humans.Store.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using Humans.Store.Jobs;
using Humans.Store.Mcp;
using Humans.Store.Models;
using Humans.Store.Services;
using Humans.Store.Services.Dtos;
using Humans.Store.ViewComponents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Humans.Audit.Contracts;
using Humans.Permissions.Contracts;
using Humans.Teams.Contracts;
using Humans.Store.Controllers;

namespace Humans.Store;

public sealed class Section :
    SectionBase,
    ISectionRoles,
    ISectionAdminNav,
    ISectionHandovers,
    ISectionJobs,
    ISectionPermissions,
    ISectionPolicies,
    ISectionSettings
{
    IReadOnlyList<RoleDefinition> ISectionRoles.Roles { get; } =
    [
        new(StoreRoles.StoreAdmin, "Store Admin",
            "Quartermasters of the collective shop. They curate the catalog, mind the orders, reconcile the payments, and keep the treasury in sync.",
            "fa-solid fa-store"),
    ];

    public override void Register(IServiceCollection services, IConfiguration configuration)
    {
        EnumBadgeMap.Register(new Dictionary<Enum, string>
        {
            [OrderState.Open] = "bg-secondary",
            [OrderState.InvoiceIssued] = "bg-success",
            [BalanceState.ToPay] = "bg-warning text-dark",
            [BalanceState.ToRefund] = "bg-info text-dark",
            [ProductState.Active] = "bg-success",
            [ProductState.Inactive] = "bg-secondary",
            [InvoiceBookingState.NotBooked] = "bg-warning text-dark",
            [InvoiceBookingState.WaitingForFeed] = "bg-warning text-dark",
            [InvoiceBookingState.Booked] = "bg-success",
            [InvoiceBookingState.Stopped] = "bg-danger",
            [InvoiceBookingState.NeedsReview] = "bg-danger",
            [StripeReconciliationStatus.Recorded] = "bg-success",
            [StripeReconciliationStatus.Pending] = "bg-warning text-dark",
            [StripeReconciliationStatus.Missing] = "bg-danger",
            [StripeReconciliationStatus.Unmatched] = "bg-warning text-dark",
            [StripeReconciliationStatus.Unpaid] = "bg-secondary",
            [StripeReconciliationStatus.RecordedFailed] = "bg-danger",
            [StripeReconciliationStatus.NotInStripe] = "bg-warning text-dark",
            [StripeReconciliationStatus.SettledInStripe] = "bg-warning text-dark",
            [StripeReconciliationStatus.FailedInStripe] = "bg-danger",
            [StripeReconciliationStatus.Mismatch] = "bg-warning text-dark",
            [StripeReconciliationStatus.Duplicate] = "bg-danger",
            [StripeReconciliationStatus.Failed] = "bg-danger",
            [StripeReconciliationStatus.StripeOnly] = "bg-secondary",
        });

        services.AddSingleton<IAuditActionContributor, StoreAuditActions>();

        services.AddSectionDbContext<StoreDbContext>(sentinelTable: "store_orders");

        services.AddSingleton<IStoreRepository, Repository>();
        services.AddScoped<StoreCaller>();
        services.AddScoped<Service>();
        services.AddScoped<CatalogService>();
        services.AddScoped<StoreEvents>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<IStoreAccountingRead>(sp => sp.GetRequiredService<Service>());
        services.AddScoped<StoreTransferBooking>();
        services.AddScoped<StripeCheckJob>();

        services.AddScoped<IAuthorizationHandler, OrderAuthorizationHandler>();

        services.AddMcpServer().WithTools<StoreCampsTool>();
    }

    IEnumerable<AdminNavGroup> ISectionAdminNav.Groups() =>
    [
        AdminGroup([
            AdminLink<StoreAdminController>("Catalog", nameof(StoreAdminController.Catalog), "fa-solid fa-tags", StorePolicies.Read),
            AdminLink<StoreAdminController>("Summary", nameof(StoreAdminController.Summary), "fa-solid fa-chart-column", StorePolicies.Read),
            AdminLink<StoreAdminController>("Payments", nameof(StoreAdminController.Payments), "fa-solid fa-credit-card", StorePolicies.Read),
            AdminLink<StoreAdminController>("Team transfers", nameof(StoreAdminController.Transfers), "fa-solid fa-right-left", StorePolicies.Read),
        ]),
    ];

    void ISectionPolicies.AddPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(StorePolicies.Read, policy =>
            policy.RequireRole(StoreRoles.StoreAdmin, FinanceRoles.FinanceAdmin, RoleNames.Board, RoleNames.Admin));

        options.AddPolicy(StorePolicies.Manage, policy =>
            policy.RequireRole(StoreRoles.StoreAdmin, FinanceRoles.FinanceAdmin, RoleNames.Admin));
    }

    IEnumerable<SettingsTab> ISectionSettings.Tabs() =>
    [
        new SettingsTab("store", "Settings_TabStore", typeof(StoreSettingsTabViewComponent), StorePolicies.Manage),
    ];

    IEnumerable<RecurringJobDescriptor> ISectionJobs.Jobs(IServiceProvider services)
    {
        yield return new RecurringJobDescriptor("store-stripe-check", typeof(StripeCheckJob), "25 4 * * *",
            "Settles Store refunds that Stripe has finished, and logs an error when Stripe and Humans differ. See `/Store/Admin/Payments`.");
    }

    IEnumerable<Handover> ISectionHandovers.Handovers() => [EventIdsHandover.Handover];

    IReadOnlyList<Permission> ISectionPermissions.Permissions { get; } =
    [
        new(StorePermissions.Manage, "Store_Permission_TeamOrders_Title", "Store_Permission_TeamOrders_Blurb",
            [TeamOwner.Kind], TopLevelOnly: true, AdminRoles: [StoreRoles.StoreAdmin, TeamsRoles.TeamsAdmin],
            typeof(StoreResource)),
    ];
}
