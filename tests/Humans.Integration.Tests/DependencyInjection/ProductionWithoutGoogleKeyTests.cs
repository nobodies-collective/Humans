using System.Net;
using AwesomeAssertions;
using Humans.Google.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Humans.Integration.Tests.DependencyInjection;

/// <summary>Production starts without a Google key, and then refuses Google work instead of pretending it was done.</summary>
public class ProductionWithoutGoogleKeyTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    protected override HumansWebApplicationFactory CreateFactory(string connectionString) =>
        new KeylessProductionFactory(connectionString);

    [HumansFact(Timeout = 120000)]
    public async Task Startup_NoKey_ServesWithoutStandIns()
    {
        (await Client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
        Factory.Services.GetRequiredService<IHostEnvironment>().IsProduction().Should().BeTrue();

        await using var scope = Factory.Services.CreateAsyncScope();
        foreach (var type in Factory.RegisteredServices
                     .Where(d => !d.IsKeyedService && d.ServiceType.Assembly == typeof(Google.Section).Assembly
                         && d.ServiceType.IsInterface)
                     .Select(d => d.ServiceType).Distinct())
            scope.ServiceProvider.GetRequiredService(type).GetType().Name.Should().NotStartWith("Stub", type.Name);
    }

    [HumansFact(Timeout = 120000)]
    public async Task GoogleCall_NoKey_NamesTheMissingSetting()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var google = scope.ServiceProvider.GetRequiredService<IGoogleSyncService>();

        var act = () => google.IsFolderReachableAsync("root");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*GoogleWorkspace:ServiceAccountKeyPath*GoogleWorkspace:ServiceAccountKeyJson*");
    }

    private sealed class KeylessProductionFactory(string connectionString) : HumansWebApplicationFactory(connectionString)
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("GoogleWorkspace:ServiceAccountKeyPath", "");
            builder.UseSetting("GoogleWorkspace:ServiceAccountKeyJson", "");
        }
    }
}
