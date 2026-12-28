using System.Globalization;
using System.Net;
using System.Security.Claims;
using Humans.Agent.Services.Preload;
using Humans.Backdoor.OAuth;
using Humans.Base.Interfaces;
using Humans.Consent.Services;
using Humans.Cron.Services;
using Humans.DemoData.Telling;
using Humans.Email.Services;
using Humans.Google.Services.Workspace;
using Humans.Holded.Services;
using Humans.LLMs.Services.Anthropic;
using Humans.Pleo.Services;
using Humans.Rideshare.Services.Routing;
using Humans.Stripe.Services;
using Humans.Tickets.Contracts;
using Humans.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using NodaTime;
using OpenIddict.Core;
using OpenIddict.Server;

namespace Humans.DemoData.Host;

/// <summary>
/// The real app on a demo database: nothing scheduled runs, no mail leaves, and no other service is called (<see cref="NoNetwork"/>). With
/// <paramref name="clock"/> it lives at the story's time; without one it is the app a person opens.
/// </summary>
internal sealed class DemoApp(string connectionString, DemoFiles files, PretendLegalRepository legal, IClock? clock = null)
    : WebApplicationFactory<Program>
{
    /// <summary>What a test puts in place of the app's own services.</summary>
    public Action<IServiceCollection>? Change { get; init; }

    /// <summary>The address people open. Only on this machine.</summary>
    public string Listen(int port)
    {
        UseKestrel(options => options.Listen(IPAddress.Loopback, port));
        StartServer();
        var url = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            .Replace(IPAddress.Loopback.ToString(), "localhost", StringComparison.Ordinal);
        ClientOptions.BaseAddress = new Uri(url);
        return url;
    }

    /// <summary>Runs <paramref name="act"/> with <paramref name="person"/> signed in, as if they had sent a request.</summary>
    public async Task<T> AsAsync<T>(Person person, Func<IServiceProvider, Task<T>> act)
    {
        await using var scope = Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var signedIn = await services.GetRequiredService<IClaimsTransformation>().TransformAsync(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person.Id.ToString())], nameof(DemoData))));
        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext
        {
            RequestServices = services,
            User = signedIn,
            Request = { Scheme = "http", Host = new HostString("localhost") },
        };
        try
        {
            return await act(services);
        }
        finally
        {
            accessor.HttpContext = null;
        }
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
        if (clock is not null)
        {
            // Refused mail, a newsletter service that doesn't answer and a key that ran out are part of the story.
            foreach (var name in new[] { typeof(EmailOutboxProcessor).FullName, typeof(CronRunner).FullName, typeof(StripeMirrorService).FullName, "Humans.MailerLite.Services" })
                builder.UseSetting($"Serilog:MinimumLevel:Override:{name}", "Fatal");
        }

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
                // Who the bank files pay from. The IBAN is one that Spanish payment companies give out for tests.
                ["Sepa:CreditorName"] = "Asociación Elsewhere",
                ["Sepa:CreditorIban"] = "ES7921000813610123456789",
                ["Sepa:CreditorBic"] = "CAIXESBBXXX",
                ["Sepa:CreditorIdentifier"] = "ES95000G00000000",
                ["Sepa:MaxPayoutPerTransfer"] = "1000",
                ["Sepa:TreasuryAccountId"] = PretendHolded.Bank.Id,
                ["Sepa:TreasuryLedgerAccount"] = PretendHolded.Bank.Account.ToString(CultureInfo.InvariantCulture),
                ["Anthropic:ApiKey"] = "demo",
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
            // The library behind "Sign in with Humans" has a clock of its own.
            services.Configure<OpenIddictCoreOptions>(options => options.TimeProvider = new StoryTime(clock));
            services.Configure<OpenIddictServerOptions>(options => options.TimeProvider = new StoryTime(clock));
        }

        services.Replace(ServiceDescriptor.Singleton<IFileStorage>(sp =>
            new FileSystemFileStorage(files, sp.GetRequiredService<ILogger<FileSystemFileStorage>>())));
        services.Replace(ServiceDescriptor.Singleton<IGuideContentSource, CheckoutGuide>());
        services.Replace(ServiceDescriptor.Singleton<IGitHubLegalDocumentConnector>(legal));
        services.Replace(ServiceDescriptor.Singleton<IRouteProvider, PretendRoads>());
        services.Replace(ServiceDescriptor.Singleton<IAnthropicClient, PretendAssistant>());
        services.Replace(ServiceDescriptor.Singleton(sp => ActivatorUtilities.CreateInstance<CommunityFaqReader>(sp, new PretendFaq())));
        services.AddHttpClient(BackdoorClientMetadataReader.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new PretendNotesApp());
        services.AddSingleton<PretendPostOffice>();
        services.Replace(ServiceDescriptor.Singleton<IEmailTransport>(sp => sp.GetRequiredService<PretendPostOffice>()));
        services.AddSingleton(sp => new PretendTicketShop(files, sp.GetRequiredService<IClock>()));
        services.AddSingleton<ITicketingPlatform>(sp => sp.GetRequiredService<PretendTicketShop>());
        AddVendors(services);
        services.Configure<MvcOptions>(options => options.Filters.Add(new AnswerHeaders()));
        // Asks for one answer in a language. The app's own switch would change what the person chose.
        services.PostConfigure<RequestLocalizationOptions>(options => options.AddInitialRequestCultureProvider(new CustomRequestCultureProvider(context =>
            Task.FromResult(context.Request.Headers["X-Screen-Language"].FirstOrDefault() is { } language ? new ProviderCultureResult(language) : null))));

        // A story signs in hundreds of times a minute, over plain http.
        services.PostConfigure<RateLimiterOptions>(options => options.GlobalLimiter = null);
        services.ConfigureApplicationCookie(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
        Change?.Invoke(services);
    }

    /// <summary>Only what is on the other end of the line changes: the sections keep their own clients.</summary>
    private void AddVendors(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IDriveInventoryClient, PretendDrive>());
        services.AddSingleton(sp => new PretendHolded(files, sp.GetRequiredService<IClock>()));
        services.AddHttpClient<IHoldedClient, HoldedClient>()
            .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<PretendHolded>().NewLine());
        services.PostConfigure<HoldedClientOptions>(options => options.ApiKey = "demo");

        services.AddSingleton(sp => new PretendPleo(files, sp.GetRequiredService<IClock>()));
        services.AddHttpClient<IPleoClient, PleoClient>()
            .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<PretendPleo>().NewLine());
        services.PostConfigure<PleoClientOptions>(options => (options.ApiKey, options.CompanyId) = ("demo", PretendPleo.Company));

        services.AddSingleton(sp => new PretendStripe(files, sp.GetRequiredService<IClock>(), sp.GetRequiredService<PretendTicketShop>()));
        services.AddSingleton<global::Stripe.IHttpClient>(sp =>
            new global::Stripe.SystemNetHttpClient(new HttpClient(sp.GetRequiredService<PretendStripe>().NewLine())));
        services.PostConfigure<StripeMirrorOptions>(options => options.Accounts = [.. PretendStripe.Accounts]);
        services.PostConfigure<StripeSettings>(options =>
            (options.StoreKey, options.StoreWebhookSecret) = (PretendStripe.CheckoutKey, PretendStripe.MessageSecret));
        // It tries the keys on the real Stripe.
        services.Remove(services.Single(s => s.ImplementationType == typeof(StripeStartupSmokeService)));

        services.AddSingleton<IPretendVendor>(sp => sp.GetRequiredService<PretendHolded>());
        services.AddSingleton<IPretendVendor>(sp => sp.GetRequiredService<PretendPleo>());
        services.AddSingleton<IPretendVendor>(sp => sp.GetRequiredService<PretendStripe>());
    }

    private sealed class StoryTime(IClock clock) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => clock.GetCurrentInstant().ToDateTimeOffset();
    }
}
