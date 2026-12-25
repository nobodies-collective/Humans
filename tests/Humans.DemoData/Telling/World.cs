using System.Security.Claims;
using Humans.Base.Authorization;
using Humans.DemoData.Host;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Testing;

namespace Humans.DemoData.Telling;

/// <summary>
/// The app while a story is told in it. A story acts through people: on the app's pages with <see cref="BrowseAsync"/>,
/// or through a section's services with <see cref="AsAsync"/>. It never touches the database.
/// </summary>
/// <param name="app">Running on <paramref name="clock"/>.</param>
/// <param name="clock">The story's own time.</param>
/// <param name="gate">The day this year's event opens its gate. Every other day of the story is counted from it.</param>
/// <param name="legal">Where the story publishes legal texts.</param>
internal sealed class World(DemoApp app, FakeClock clock, LocalDate gate, PretendLegalRepository legal) : IDisposable
{
    public static readonly DateTimeZone Zone = DateTimeZoneProviders.Tzdb["Europe/Madrid"];

    private readonly Dictionary<Guid, Browser> _browsers = [];

    public LocalDate Gate => gate;

    public PretendLegalRepository Legal => legal;

    public Cast Cast { get; } = new();

    public Instant Now => clock.GetCurrentInstant();

    /// <summary>Time only moves forward.</summary>
    public void MoveTo(Instant instant)
    {
        if (instant > clock.GetCurrentInstant())
            clock.Reset(instant);
    }

    /// <summary>A <paramref name="day"/> counted from the gate opening: negative is before.</summary>
    public Instant At(int day, LocalTime time) => Gate.PlusDays(day).At(time).InZoneLeniently(Zone).ToInstant();

    /// <summary>A browser this person is signed in on. The story keeps it, so they sign in once.</summary>
    public async Task<Browser> BrowseAsync(Person person)
    {
        if (_browsers.TryGetValue(person.Id, out var open))
            return open;

        var browser = NewBrowser(person.Name);
        await browser.OpenAsync($"/dev/login/users/{person.Id}?returnUrl=/Legal");
        return _browsers[person.Id] = browser;
    }

    /// <summary>A browser nobody is signed in on.</summary>
    public Browser NewBrowser(string who) => new(
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") }), who);

    /// <summary>
    /// Runs <paramref name="act"/> with <paramref name="person"/> signed in, so the section checks their permissions and
    /// records them as the one who did it.
    /// </summary>
    public async Task<T> AsAsync<T>(Person person, Func<IServiceProvider, Task<T>> act)
    {
        await using var scope = app.Services.CreateAsyncScope();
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

    public Task AsAsync(Person person, Func<IServiceProvider, Task> act) => AsAsync(person, async services =>
    {
        await act(services);
        return true;
    });

    /// <summary>What the app does on its own: a nightly job, an import.</summary>
    public async Task AsAppAsync(string job, Func<IServiceProvider, Task> act)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter(job);
        await act(scope.ServiceProvider);
    }

    public void Dispose()
    {
        foreach (var browser in _browsers.Values)
            browser.Dispose();
    }
}
