using Humans.Base.Interfaces;
using Humans.Holded.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>The money paths with Holded answered at the HTTP edge and SEPA payouts configured.</summary>
internal sealed class FinanceWebApplicationFactory(string connectionString) : MoneyWebApplicationFactory(connectionString)
{
    public FakeHolded Holded => _holded ??= new FakeHolded(Clock);

    private FakeHolded? _holded;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Sepa:CreditorName"] = "Nobodies Collective",
            ["Sepa:CreditorIban"] = "ES7921000813610123456789",
            ["Sepa:CreditorIdentifier"] = "G00000000001",
            ["Sepa:TreasuryAccountId"] = FakeHolded.BankAccountId,
            ["Sepa:TreasuryLedgerAccount"] = "57200001",
        }));
        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<HoldedClientOptions>(o =>
            {
                o.ApiKey = "test";
                o.BaseUrl = "https://holded.test";
            });
            // A typed client goes by its interface name.
            services.AddHttpClient(nameof(IHoldedClient)).ConfigurePrimaryHttpMessageHandler(() => Holded);

            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage, InMemoryFileStorage>();
        });
    }
}
