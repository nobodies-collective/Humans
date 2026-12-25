using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using Humans.Base.Interfaces;
using Humans.BoxOffice.Services;
using Humans.Development.Services;
using Humans.Email.Contracts;
using Humans.Email.Services;
using Humans.Stripe.Contracts;
using Humans.Stripe.Services;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NodaTime;
using NSubstitute;
using Stripe;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>
/// The app with its money paths live: Stripe answered at the HTTP edge, mail kept in the outbox, a clock the test moves
/// and one-off Cron work that waits until the test runs it.
/// </summary>
internal sealed class MoneyWebApplicationFactory(string connectionString) : HumansWebApplicationFactory(connectionString)
{
    public MovableClock Clock { get; } = new();

    public FakeStripe Stripe => _stripe ??= new FakeStripe(Clock);

    public QueuedCron Cron { get; } = new();

    /// <summary>The paths pretix answers with a 503; null answers them all.</summary>
    public Func<string, bool>? PretixFault { get; set; }

    public ConcurrentQueue<string> PretixRequests { get; } = new();

    private FakeStripe? _stripe;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Pretix:BaseUrl"] = "https://pretix.test/",
            ["Pretix:Organizer"] = "nobodies",
            ["Pretix:ApiToken"] = "test",
        }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);

            services.AddSingleton<global::Stripe.IHttpClient>(
                new SystemNetHttpClient(new HttpClient(Stripe), maxNetworkRetries: 0));
            services.RemoveAll<IStripeService>();
            services.AddScoped<IStripeService, StripeService>();
            services.PostConfigure<StripeSettings>(s => s.TicketsKey = s.StoreKey = s.WebhookRegistrarKey = string.Empty);
            services.PostConfigure<BoxOfficeSettings>(s =>
            {
                s.SecretKey = "sk_test_fake";
                s.WebhookSecret = FakeStripe.WebhookSecret;
            });
            services.PostConfigure<StripeMirrorOptions>(o =>
            {
                foreach (var account in o.Accounts)
                    account.ApiKey = "rk_test_fake";
            });

            // The real outbox, so a mail is a row to read; the transport behind it never sends.
            services.RemoveAll<IEmailService>();
            services.AddScoped<IEmailService, OutboxEmailService>();
            services.RemoveAll<IEmailTransport>();
            services.AddScoped(_ => Substitute.For<IEmailTransport>());

            // PretixPlatform's typed client goes by its class name.
            services.AddHttpClient("PretixPlatform").ConfigurePrimaryHttpMessageHandler(() => new FakePretix(this));

            services.RemoveAll<ICronRunNow>();
            services.AddSingleton<ICronRunNow>(Cron);
        });
    }

    /// <summary>
    /// An active member of the Volunteers team with a legal name and a verified email. Unlike a dev persona, not marked
    /// fake, so others can buy for them.
    /// </summary>
    public async Task<TestMember> CreateMemberAsync(string firstName, params string[] roles)
    {
        var id = Guid.NewGuid();
        var email = $"{firstName.ToLowerInvariant()}-{id.ToString("N")[..6]}@example.test";
        await AsSystemAsync(async sp =>
        {
            var now = Clock.GetCurrentInstant();
            Require((await sp.GetRequiredService<IAccountProvisioningService>().CreateAccountAsync(id, firstName, now, now)).Count == 0, "account");
            Require((await sp.GetRequiredService<IUserEmailService>().AddVerifiedEmailAsync(id, email)).ErrorKey is null, "email");
            Require((await sp.GetRequiredService<IProfileEditorService>().SaveProfileAsync(
                id, DevPersonaSeeder.BuildPersonaProfileRequest(firstName, firstName, "Prueba", "Test member"))).Succeeded, "profile");
            await sp.GetRequiredService<DevPersonaSeeder>().EnsureActiveAsync(id);
            await sp.GetRequiredService<ISystemTeamSync>().SyncMembershipForUserAsync(id, SystemTeamType.Volunteers);
            foreach (var role in roles)
                Require((await sp.GetRequiredService<ISystemRoleWrite>().AssignRoleAsync(id, role, id, "Test member")).Success, role);
        });

        // https, so the browser-side cookie rules of production hold here too.
        var http = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var login = await http.GetAsync($"/dev/login/users/{id}");
        Require(login.StatusCode == HttpStatusCode.Redirect, "sign-in");
        return new TestMember(id, $"{firstName} Prueba", email, http);

        static void Require(bool ok, string step)
        {
            if (!ok)
                throw new InvalidOperationException($"Creating the test member failed at: {step}.");
        }
    }

    /// <summary>Runs a job once, as Cron does: a fresh scope, the system caller named after the job.</summary>
    public Task RunJobAsync<TJob>() where TJob : IRecurringJob =>
        AsSystemAsync(sp => sp.GetRequiredService<TJob>().ExecuteAsync(CancellationToken.None), typeof(TJob).Name);

    /// <summary>Runs the one-off work waiting for <paramref name="jobId"/>, each in its own scope.</summary>
    public async Task RunQueuedAsync(string jobId)
    {
        foreach (var work in Cron.Take(jobId))
            await AsSystemAsync(sp => work(sp, CancellationToken.None), jobId);
    }

    public Task AsSystemAsync(Func<IServiceProvider, Task> work, string caller = "Test") =>
        AsSystemAsync(async sp =>
        {
            await work(sp);
            return true;
        }, caller);

    public async Task<T> AsSystemAsync<T>(Func<IServiceProvider, Task<T>> work, string caller = "Test")
    {
        await using var scope = Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter(caller);
        return await work(scope.ServiceProvider);
    }
}

/// <summary>A pretix whose events are over, offline and have nothing left to shred.</summary>
internal sealed class FakePretix(MoneyWebApplicationFactory factory) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        factory.PretixRequests.Enqueue($"{request.Method} {path}");
        if (factory.PretixFault?.Invoke(path) == true)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("down") });
        var body = path.EndsWith("/shredders/", StringComparison.Ordinal)
            ? """{"count":0,"next":null,"previous":null,"results":[]}"""
            : """{"slug":"burn","live":false}""";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
    }
}

/// <summary>Real time plus whatever the test added.</summary>
internal sealed class MovableClock : IClock
{
    private Duration _ahead = Duration.Zero;

    public Instant GetCurrentInstant() => SystemClock.Instance.GetCurrentInstant() + _ahead;

    public void Advance(Duration by) => _ahead += by;
}

/// <summary>Keeps one-off Cron work until the test runs it.</summary>
internal sealed class QueuedCron : ICronRunNow
{
    private readonly ConcurrentQueue<(string JobId, Func<IServiceProvider, CancellationToken, Task> Work)> _queue = new();

    public void Run<TJob>(string jobId, Func<TJob, CancellationToken, Task> run) where TJob : notnull =>
        _queue.Enqueue((jobId, (sp, ct) => run(sp.GetRequiredService<TJob>(), ct)));

    public void RunAfter<TJob>(string jobId, TimeSpan delay, Func<TJob, CancellationToken, Task> run) where TJob : notnull =>
        Run(jobId, run);

    public IReadOnlyList<Func<IServiceProvider, CancellationToken, Task>> Take(string jobId)
    {
        var taken = new List<Func<IServiceProvider, CancellationToken, Task>>();
        for (var left = _queue.Count; left > 0 && _queue.TryDequeue(out var item); left--)
            if (string.Equals(item.JobId, jobId, StringComparison.Ordinal))
                taken.Add(item.Work);
            else
                _queue.Enqueue(item);
        return taken;
    }
}

/// <summary>A signed-in member with their own browser.</summary>
internal sealed partial record TestMember(Guid Id, string LegalName, string Email, HttpClient Http)
{
    private string? _token;

    public async Task<string> GetHtmlAsync(string url)
    {
        var response = await Http.GetAsync(url);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"GET {url} answered {(int)response.StatusCode}.");
        return await response.Content.ReadAsStringAsync();
    }

    public async Task<HttpResponseMessage> PostAsync(string url, params (string Name, string? Value)[] fields)
    {
        var token = await TokenAsync();
        using var form = new FormUrlEncodedContent(fields.Where(f => f.Value is not null)
            .Select(f => KeyValuePair.Create(f.Name, f.Value!))
            .Append(KeyValuePair.Create("__RequestVerificationToken", token)));
        return await Http.PostAsync(url, form);
    }

    /// <summary>The antiforgery token every signed-in page carries.</summary>
    public async Task<string> TokenAsync() =>
        _token ??= TokenIn(await GetHtmlAsync("/Tickets/Buy/Mine"));

    public static string TokenIn(string html) => AntiforgeryToken().Match(html).Groups["token"].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"(?<token>[^\"]+)\"", RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex AntiforgeryToken();
}
