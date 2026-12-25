using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Base.Models.Tables;
using Humans.Base.Hosting;
using Humans.Base.Interfaces;
using Humans.Budget.Authorization;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Budget.Jobs;
using Humans.Budget.Models;
using Humans.Budget.Services;
using Humans.Budget.Services.Demo;
using Humans.Finance.Contracts;
using Humans.Issues.Contracts;
using Humans.Permissions.Contracts;
using Humans.Teams.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Humans.Budget.Controllers;

namespace Humans.Budget;

public sealed class Section :
    SectionBase,
    IIssueQueueOwner,
    ISectionAdminNav,
    ISectionHandovers,
    ISectionJobs,
    ISectionNav,
    ISectionPermissions
{
    public override void Register(IServiceCollection services, IConfiguration configuration)
    {
        EnumBadgeMap.Register(new Dictionary<Enum, string>
        {
            [BudgetYearStatus.Draft] = "bg-warning text-dark",
            [BudgetYearStatus.Active] = "bg-success",
            [BudgetYearStatus.Closed] = "bg-secondary",
            [CategoryAccess.Editable] = "bg-success",
            [CategoryAccess.ReadOnly] = "bg-secondary",
        });

        services.AddSingleton<IAuditActionContributor, BudgetAuditActions>();
        services.AddSectionDbContext<BudgetDbContext>(sentinelTable: "budget_years");

        services.AddSingleton<IBudgetRepository, BudgetRepository>();
        services.AddScoped<BudgetService>();
        services.AddScoped<IBudgetManagement>(sp => sp.GetRequiredService<BudgetService>());
        services.AddScoped<IBudgetService>(sp => sp.GetRequiredService<BudgetService>());

        services.AddScoped<TicketingBudgetService>();
        services.AddScoped<ITicketingBudgetService>(sp => sp.GetRequiredService<TicketingBudgetService>());
        services.AddScoped<TicketingBudgetSyncJob>();

        // Its writes check no permission, so Production cannot even resolve it.
        if (DemoRegistration.IsDemoEnvironment(configuration))
            services.AddScoped<BudgetSeeding>();
        services.AddDemoStory<BudgetDemoStory>(configuration);

        services.AddScoped<IAuthorizationHandler, BudgetAuthorizationHandler>();
    }

    string IIssueQueueOwner.QueueKey => "Budget";

    string IIssueQueueOwner.AreaLabelResourceKey => "Issues_Area_Budget";

    IReadOnlyList<string> IIssueQueueOwner.PathSegments => ["finance", "budget"];

    IReadOnlyList<string> IIssueQueueOwner.OwningRoles => [FinanceRoles.FinanceAdmin];

    IEnumerable<AdminNavGroup> ISectionAdminNav.Groups() =>
    [
        AdminGroup([
            // "BudgetAdmin", not "Finance": the tag helper resolves controller names, not routes, and a name that
            // resolves to no action renders the anchor with no href.
            AdminLink<BudgetAdminController>("Overview", nameof(BudgetAdminController.Index), "fa-solid fa-coins", FinancePolicies.Read),
        ]),
    ];

    IEnumerable<Handover> ISectionHandovers.Handovers() => [AuditLogHandover.Handover, YearEventHandover.Handover];

    IEnumerable<RecurringJobDescriptor> ISectionJobs.Jobs(IServiceProvider services)
    {
        yield return new RecurringJobDescriptor(
            "budget-ticketing-sync", typeof(TicketingBudgetSyncJob), "35 4 * * *",
            "Turns each week's ticket sales into actual amounts on the budget's ticketing lines.");
    }

    IEnumerable<MemberNavItem> ISectionNav.Items() =>
        [new("Nav_Budget", Controller: "Budget", Action: "Summary", Policy: PolicyNames.AppAccess, Weight: 70)];

    IReadOnlyList<Permission> ISectionPermissions.Permissions { get; } =
    [
        new(BudgetPermissions.Manage, "Budget_Permission_Edit_Title", "Budget_Permission_Edit_Blurb",
            [TeamOwner.Kind], TopLevelOnly: true, AdminRoles: [FinanceRoles.FinanceAdmin], typeof(BudgetResource)),
    ];
}
