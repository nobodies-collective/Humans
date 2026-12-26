using System.Net;
using Humans.Base.Interfaces;
using Humans.Consent.Services;
using Humans.Email.Services;
using Humans.Rideshare.Services.Routing;
using Humans.Tickets.Contracts;
using Humans.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>
/// The real app on a demo database: nothing scheduled runs, no mail leaves, and no other service is called (<see cref="NoNetwork"/>). With
/// <paramref name="clock"/> it lives at the story's time; without one it is the app a person opens.
/// </summary>
internal sealed class DemoApp(string connectionString, DemoFiles files, PretendLegalRepository legal, IClock? clock = null)
    : WebApplicationFactory<Program>
{
    /// <summary>The address people open. Only on this machine.</summary>
    public string Listen(int port)
    {
        UseKestrel(options => options.Listen(IPAddress.Loopback, port));
        StartServer();
        return Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            .Replace(IPAddress.Loopback.ToString(), "localhost", StringComparison.Ordinal);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not Development: pages look as they do in production, and dev sign-in still works.
        builder.UseEnvironment("Testing");
        builder.UseSetting("Cron:SchedulerEnabled", "false");
        builder.UseSetting("hostBuilder:reloadConfigOnChange", "false");
        builder.UseSetting("AllowedHosts", "localhost;127.0.0.1");
        // Failed calls to other services are normal here, so only errors are worth reading while the story is told.
        builder.UseSetting("Serilog:MinimumLevel:Default", clock is null ? "Warning" : "Error");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft", "Error");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.Hosting.Lifetime", "Error");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore", "Error");
        builder.UseStaticWebAssets();
        builder.ConfigureAppConfiguration((context, config) =>
        {
            // Uploaded files live beside the demo database, never in the checkout's wwwroot.
            context.HostingEnvironment.WebRootFileProvider = new CompositeFileProvider(
                context.HostingEnvironment.WebRootFileProvider, files.WebRoot);
            config.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["DevAuth:Enabled"] = "true",
                ["Authentication:Google:ClientId"] = "demo",
                ["Authentication:Google:ClientSecret"] = "demo",
                ["Email:FromAddress"] = "demo@localhost",
                ["Email:BaseUrl"] = "http://localhost",
                ["Email:OutboxBatchSize"] = clock is null ? "10" : "1000",
                ["GitHub:Owner"] = "demo",
                ["GitHub:Repository"] = "demo",
            });
        });
        builder.ConfigureTestServices(Configure);
    }

    private void Configure(IServiceCollection services)
    {
        if (clock is not null)
        {
            services.Replace(ServiceDescriptor.Singleton(clock));
            // The app waits a second between two mails; the story sends two years of them.
            services.Replace(ServiceDescriptor.Scoped<IEmailOutboxProcessor>(sp =>
            {
                var mail = ActivatorUtilities.CreateInstance<EmailOutboxProcessor>(sp);
                mail.ThrottleDelayAsync = (_, _) => Task.CompletedTask;
                return mail;
            }));
        }

        services.Replace(ServiceDescriptor.Singleton<IFileStorage>(sp =>
            new FileSystemFileStorage(files, sp.GetRequiredService<ILogger<FileSystemFileStorage>>())));
        services.Replace(ServiceDescriptor.Singleton<IGuideContentSource, CheckoutGuide>());
        services.Replace(ServiceDescriptor.Singleton<IGitHubLegalDocumentConnector>(legal));
        services.Replace(ServiceDescriptor.Scoped<IEmailTransport, StubEmailTransport>());
        services.Replace(ServiceDescriptor.Singleton<IRouteProvider, PretendRoads>());
        services.AddSingleton(sp => new PretendTicketShop(files, sp.GetRequiredService<IClock>()));
        services.AddSingleton<ITicketingPlatform>(sp => sp.GetRequiredService<PretendTicketShop>());

        // A story signs in hundreds of times a minute, over plain http.
        services.PostConfigure<RateLimiterOptions>(options => options.GlobalLimiter = null);
        services.ConfigureApplicationCookie(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
    }
}
