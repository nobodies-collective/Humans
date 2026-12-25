using System.Net;
using System.Text.RegularExpressions;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using Humans.Base.Interfaces;
using Humans.Development.Services;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NodaTime;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>The app with a clock the test moves, members who sign in and jobs run by hand.</summary>
internal class MoneyWebApplicationFactory(string connectionString) : HumansWebApplicationFactory(connectionString)
{
    public MovableClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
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

/// <summary>Real time plus whatever the test added.</summary>
internal sealed class MovableClock : IClock
{
    private Duration _ahead = Duration.Zero;

    public Instant GetCurrentInstant() => SystemClock.Instance.GetCurrentInstant() + _ahead;

    public void Advance(Duration by) => _ahead += by;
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
