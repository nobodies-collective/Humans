using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Configuration;
using Humans.Base.Interfaces;
using Humans.Base.Hosting;
using Humans.Base.Models.Tables;
using Humans.Development.Controllers;
using Humans.Development.Data;
using Humans.Development.Models;
using Humans.Development.Services;

namespace Humans.Development;

/// <summary>
/// The reference pages work in every environment. Only a known non-Production host registers seed services.
/// </summary>
public sealed class Section : SectionBase, ISectionAdminNav
{
    public override void Register(IServiceCollection services, IConfiguration configuration)
    {
        EnumBadgeMap.Register(new Dictionary<Enum, string>
        {
            [RuleVerdict.Do] = "bg-success",
            [RuleVerdict.Dont] = "bg-danger",
            [FormatOverlap.SameOutput] = "bg-warning text-dark",
            [TranslationState.Complete] = "bg-success",
            [PaletteMemberState.Active] = "bg-success",
            [PaletteMemberState.Pending] = "bg-warning text-dark",
            [PaletteMemberState.Suspended] = "bg-danger",
        });

        if (!configuration.IsNonProductionHost())
        {
            return;
        }

        services.AddScoped<DevelopmentCampRoleSeeder>();
        services.AddScoped<DevPersonaSeeder>();
        services.AddScoped<ContactScrubber>();
        services.AddSingleton<IAuditActionContributor, DevelopmentAuditActions>();

        // Owns no table any more; it stays until its last migration has dropped demo_ledger everywhere.
        services.AddSectionDbContext<DevelopmentDbContext>(sentinelTable: "demo_ledger");
    }

    internal static IReadOnlyList<(string Action, string Label, string ResourceKey)> ReferenceTabs { get; } =
    [
        (nameof(DevelopmentController.Index), "Color palette", "Development_ColorPalette"),
        (nameof(DevelopmentController.Components), "Components", "Development_Components"),
        (nameof(DevelopmentController.ScreenRules), "Screen rules", "Development_ScreenRules"),
        (nameof(DevelopmentController.DateFormats), "Date formats", "Development_DateFormats"),
        (nameof(DevelopmentController.Translations), "Translations", "Development_Translations"),
    ];

    IEnumerable<AdminNavGroup> ISectionAdminNav.Groups() =>
    [
        AdminGroup([
            .. ReferenceTabs.Select(tab => AdminLink<DevelopmentController>(
                tab.Label, tab.Action, "fa-solid fa-code", PolicyNames.AdminOnly)),
            AdminLink<DevSeedController>("Seed data", nameof(DevSeedController.Index), "fa-solid fa-seedling", PolicyNames.AdminOnly,
                 environmentGate: env => !env.IsProduction())
                with { IsEnabled = services => services.GetRequiredService<IConfiguration>().GetValue<bool>("DevAuth:Enabled"), },
        ]),
    ];
}
