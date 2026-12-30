using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Base.Hosting;
using Humans.Base.Interfaces;
using Humans.Base.Interfaces.Caching;
using Humans.Base.Models.Tables;
using Humans.Email.Contracts;
using Humans.Gdpr.Contracts;
using Humans.Google.Contracts;
using Humans.Permissions.Contracts;
using Humans.Roles.Authorization;
using Humans.Roles.Mcp;
using Humans.Roles.Contracts;
using Humans.Roles.Data;
using Humans.Roles.Jobs;
using Humans.Roles.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Humans.Roles.Controllers;

namespace Humans.Roles;

public sealed class Section : SectionBase, ISectionRoles, ISectionNav, ISectionAdminNav, ISectionPolicies,
    ISectionHandovers, ISectionThingsToDo, ISectionJobs
{
    IReadOnlyList<RoleDefinition> ISectionRoles.Roles { get; } =
    [
        new(RolesSystemRoles.RolesAdmin, "Roles Admin",
            "Sets up each team's coordinator role and who holds it, and can manage any team's roles. Holds no permissions itself.",
            "fa-solid fa-user-tag"),
    ];

    IEnumerable<MemberNavItem> ISectionNav.Items() =>
        [new("Nav_Roles", Controller: "Roles", Action: "Index", Weight: 21)];

    IEnumerable<AdminNavGroup> ISectionAdminNav.Groups() =>
        [AdminGroup([AdminLink<RolesController>("Roles", nameof(RolesController.Admin), "fa-solid fa-user-tag", RolesPolicies.Read)])];

    IEnumerable<Handover> ISectionHandovers.Handovers() =>
        [TeamRolesHandover.Handover, CampLeadsHandover.Handover, CampSeasonRolesHandover.Handover];

    IEnumerable<RecurringJobDescriptor> ISectionJobs.Jobs(IServiceProvider services) =>
    [
        new(RolesDailyJob.JobId, typeof(RolesDailyJob), "15 5 * * *",
            "Takes people out of the roles they stepped down from once their last day has come, and reminds them of a stepDown note they haven't written."),
    ];

    async ValueTask<IEnumerable<ThingsToDoEntry>> ISectionThingsToDo.EntriesAsync(IServiceProvider services, CancellationToken ct)
    {
        if (services.GetRequiredService<ICurrentUserContext>().UserId is null)
            return [];

        var due = (await services.GetRequiredService<IRoleStepDownService>().GetStepDownsAsync(ct)).Where(h => h.Task is not null).ToList();
        if (due.Count == 0)
            return [];

        var owners = (await services.GetRequiredService<IRoleManagementService>().GetOwnersAsync(ct)).ToDictionary(o => o.Owner, o => o.Name);
        var localizer = services.GetRequiredService<IStringLocalizer<RolesResource>>();
        return due.Select(h => new ThingsToDoEntry($"role-leaving-note-{h.Id}", localizer[$"Roles_Todo_{h.Task}_Title"].Value,
            "fa-solid fa-people-arrows", RawHref: $"/Roles/LeavingNote/{h.Id}", Weight: 20)
        {
            Description = localizer[$"Roles_Todo_{h.Task}_Description", h.Role.Name, owners[h.Role.Owner]].Value,
            ActionText = localizer[$"Roles_Todo_{h.Task}_Action"].Value,
        });
    }

    void ISectionPolicies.AddPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(RolesPolicies.Read, policy => policy.RequireRole(RolesSystemRoles.RolesAdmin, RoleNames.Board, RoleNames.Admin));
        options.AddPolicy(RolesManagerPolicy.Name, policy =>
            policy.RequireAuthenticatedUser().AddRequirements(new RolesManagerRequirement()));
    }

    public override void Register(IServiceCollection services, IConfiguration configuration)
    {
        EnumBadgeMap.Register(new Dictionary<Enum, string>
        {
            [SlotPriority.None] = "bg-light text-dark",
            [SlotPriority.Critical] = "bg-danger",
            [SlotPriority.Important] = "bg-warning text-dark",
            [SlotPriority.NiceToHave] = "bg-secondary",

            [RolePeriod.YearRound] = "bg-light text-dark",
            [RolePeriod.Build] = "bg-info",
            [RolePeriod.Event] = "bg-success",
            [RolePeriod.Strike] = "bg-secondary",

            [StepDownState.NoteMissing] = "bg-warning text-dark",
            [StepDownState.Waiting] = "bg-secondary",
            [StepDownState.Talk] = "bg-warning text-dark",
            [StepDownState.Done] = "bg-success",
        });

        services.AddScoped<IAuthorizationHandler, RolesManagerHandler>();
        services.AddMcpServer().WithTools<RolesTool>().WithTools<RoleManagerTool>();

        services.AddSingleton<IAuditActionContributor, RolesAuditActions>();
        services.AddSectionDbContext<RolesDbContext>(sentinelTable: "role_definitions");

        services.AddSingleton<IRoleRepository, RoleRepository>();

        services.AddKeyedScoped<IRoleManagementService, RoleService>(CachingRoleService.InnerServiceKey);
        services.AddSingleton<CachingRoleService>();
        services.AddSingleton<IRoleManagementService>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddSingleton<IRoleService>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddSingleton<IRoleWrite>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddSingleton<IRoleSeeding>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddSingleton<IPermissionSource>(sp => sp.GetRequiredService<CachingRoleService>());

        // Erasure and the merge change cached rows, so the fan-outs bind to the decorator.
        services.AddScoped<IUserDataContributor>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddScoped<IUserMerge>(sp => sp.GetRequiredService<CachingRoleService>());

        services.AddScoped<IRoleStepDownService, RoleStepDownService>();
        services.AddScoped<RolesEmails>();
        services.AddScoped<IEmailPreviewContributor, RolesEmailPreviews>();
        services.AddScoped<RolesDailyJob>();

        services.AddScoped<IGoogleGroupMembershipSource, RoleGoogleGroupSource>();

        services.AddSingleton<ICacheStats>(sp => sp.GetRequiredService<CachingRoleService>());
        services.AddHostedService(sp => sp.GetRequiredService<CachingRoleService>());
    }
}
