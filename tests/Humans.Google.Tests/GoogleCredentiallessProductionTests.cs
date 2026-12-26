using Humans.Audit.Contracts;
using Humans.Base.Enums;
using Humans.Google.Contracts;
using Humans.Google.Data;
using NSubstitute;
using AwesomeAssertions;
using Humans.Base.Configuration;
using Humans.Google.Health;
using Humans.Google.Services;
using Humans.Google.Services.Workspace;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Google.Tests;

public sealed class GoogleCredentiallessProductionTests
{
    /// <summary>A host without an environment name runs as Production, so it follows Production's rule.</summary>
    [HumansTheory]
    [Xunit.InlineData("Production", null)]
    [Xunit.InlineData("production", null)]
    [Xunit.InlineData(null, null)]
    [Xunit.InlineData("Production", "no-such-folder/key.json")]
    public void Registration_ProductionWithoutUsableKey_ResolvesNoStandIn(string? environment, string? keyPath)
    {
        var services = Register(environment, keyPath);

        services.Should().NotContain(d => d.ImplementationType != null
            && d.ImplementationType.Name.StartsWith("Stub", StringComparison.Ordinal));
        services.Should().ContainSingle(d => d.ServiceType == typeof(IGoogleSyncManagement)
            && d.ImplementationType == typeof(GoogleWorkspaceSyncService));
        services.Should().ContainSingle(d => d.ServiceType == typeof(IGoogleDriveSync)
            && d.ImplementationType == typeof(GoogleDriveAccessSyncService));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        Clients(scope.ServiceProvider).Should().AllSatisfy(client =>
            client.GetType().Name.Should().NotStartWith("Stub"));
    }

    [HumansTheory]
    [Xunit.InlineData("Development", null, typeof(StubGoogleSyncService))]
    [Xunit.InlineData("Staging", null, typeof(StubGoogleSyncService))]
    [Xunit.InlineData("Testing", null, typeof(StubGoogleSyncService))]
    [Xunit.InlineData("Staging", "key.json", typeof(GoogleWorkspaceSyncService))]
    [Xunit.InlineData("Production", "key.json", typeof(GoogleWorkspaceSyncService))]
    public void Registration_OutsideProduction_TheKeyDecides(string environment, string? keyPath, Type expected)
    {
        Register(environment, keyPath).Should().ContainSingle(d =>
            d.ServiceType == typeof(IGoogleSyncManagement) && d.ImplementationType == expected);
    }

    [HumansFact]
    public async Task ClientCall_ProductionWithoutKey_NamesTheMissingSetting()
    {
        using var provider = Register("Production", keyPath: null).BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;
        Func<Task>[] calls =
        [
            () => sp.GetRequiredService<ITeamResourceGoogleClient>().GetDriveItemAsync("item", expectFolder: true),
            () => sp.GetRequiredService<ITeamResourceGoogleClient>().LookupGroupAsync("group@nobodies.team"),
            () => sp.GetRequiredService<IGoogleDriveActivityClient>()
                .QueryActivityAsync("item", "2026-01-01T00:00:00Z").ToListAsync().AsTask(),
            () => sp.GetRequiredService<IWorkspaceUserDirectoryClient>().ListAccountsAsync(),
            () => sp.GetRequiredService<IWorkspaceUserDirectoryClient>().SuspendAccountAsync("person@nobodies.team"),
            () => sp.GetRequiredService<IGoogleGroupMembershipClient>().ListMembershipsAsync("group"),
            () => sp.GetRequiredService<IGoogleGroupProvisioningClient>().LookupGroupIdAsync("group@nobodies.team"),
            () => sp.GetRequiredService<IGoogleGroupProvisioningClient>().GetGroupSettingsAsync("group@nobodies.team"),
            () => sp.GetRequiredService<IGoogleDrivePermissionsClient>().ListPermissionsAsync("folder"),
            () => sp.GetRequiredService<IGoogleDrivePermissionsClient>().CreateFolderAsync("parent", "Workgroup"),
            () => sp.GetRequiredService<IGoogleDirectoryClient>().ListDomainGroupsAsync(),
            () => sp.GetRequiredService<IGoogleTranslationService>().TranslateAsync(["Hola"], "es", "en"),
        ];

        foreach (var call in calls)
            await call.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*GoogleWorkspace:ServiceAccountKeyPath*GoogleWorkspace:ServiceAccountKeyJson*");
    }

    [HumansFact]
    public async Task DriveReconciliation_WithoutCredentials_UsesTheExistingNoOpBackend()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        new Section().Register(services, Configuration("Development", keyPath: null));
        var outbox = Substitute.For<IGoogleSyncOutboxRepository>();
        var audit = Substitute.For<IAuditLogService>();
        var scheduler = Substitute.For<IGoogleDriveAccessSyncScheduler>();
        services.AddSingleton(outbox);
        services.AddSingleton(audit);
        services.AddSingleton(scheduler);
        services.AddSingleton(Substitute.For<Humans.Base.Authorization.ICurrentUserContext>());
        services.AddSingleton(Substitute.For<Humans.Users.Contracts.IUserService>());
        services.AddSingleton(Substitute.For<Humans.Auth.Contracts.ISystemRoleService>());
        services.AddSingleton(Substitute.For<Humans.Permissions.Contracts.IPermissionService>());
        services.AddSingleton(Substitute.For<Humans.Teams.Contracts.ITeamService>());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        var drive = scope.ServiceProvider.GetRequiredService<IGoogleDriveSync>();

        drive.Should().BeSameAs(scope.ServiceProvider.GetRequiredService<IGoogleSyncManagement>());
        foreach (var action in new[] { SyncAction.Preview, SyncAction.Execute })
        {
            (await drive.ReconcileAllAsync(action,
                resourceType: GoogleResourceType.DriveFolder, syncSource: GoogleSyncSource.ManualSync)).Diffs.Should().BeEmpty();
            (await drive.ReconcileOneAsync("folder", action))
                .GoogleId.Should().Be("folder");
        }
        outbox.ReceivedCalls().Should().BeEmpty();
        audit.ReceivedCalls().Should().BeEmpty();
        scheduler.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task HealthCheck_WithoutCredentials_IsDegraded()
    {
        var check = new GoogleWorkspaceHealthCheck(
            Options.Create(new GoogleWorkspaceSettings()),
            NullLogger<GoogleWorkspaceHealthCheck>.Instance);

        var result = await check.CheckHealthAsync(
            new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Be("Google Workspace not configured");
    }

    private static ServiceCollection Register(string? environment, string? keyPath)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IClock>(SystemClock.Instance);
        new Section().Register(services, Configuration(environment, keyPath));
        return services;
    }

    private static IConfiguration Configuration(string? environment, string? keyPath) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [HostDefaults.EnvironmentKey] = environment,
            ["GoogleWorkspace:ServiceAccountKeyPath"] = keyPath,
        })
        .Build();

    /// <summary>Everything that talks to Google and has a stand-in, bar the sync facade, which needs other sections.</summary>
    private static object[] Clients(IServiceProvider services) =>
    [
        services.GetRequiredService<ITeamResourceGoogleClient>(),
        services.GetRequiredService<IGoogleDriveActivityClient>(),
        services.GetRequiredService<IWorkspaceUserDirectoryClient>(),
        services.GetRequiredService<IGoogleGroupMembershipClient>(),
        services.GetRequiredService<IGoogleGroupProvisioningClient>(),
        services.GetRequiredService<IGoogleDrivePermissionsClient>(),
        services.GetRequiredService<IGoogleDirectoryClient>(),
        services.GetRequiredService<IGoogleTranslationService>(),
    ];
}
