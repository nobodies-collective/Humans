using AngleSharp.Html.Parser;
using Humans.Base.Authorization;
using Humans.Cron.Domain;
using Humans.Cron.Models;
using Humans.Cron.Services;
using Humans.DemoData.Host;
using Humans.Users.Contracts;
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
    private readonly Dictionary<Guid, LocalDate> _lastSeen = [];

    public LocalDate Gate => gate;

    /// <summary>The day last year's event opened its gate.</summary>
    public LocalDate LastGate => gate.PlusYears(-1);

    public PretendLegalRepository Legal => legal;

    public Cast Cast { get; } = new();

    public Instant Now => clock.GetCurrentInstant();

    public LocalDate Today => Now.InZone(Zone).Date;

    /// <summary>Time only moves forward.</summary>
    public void MoveTo(Instant instant)
    {
        if (instant > clock.GetCurrentInstant())
            clock.Reset(instant);
    }

    /// <summary>A <paramref name="day"/> counted from the gate opening: negative is before.</summary>
    public Instant At(int day, LocalTime time) => Gate.PlusDays(day).At(time).InZoneLeniently(Zone).ToInstant();

    /// <summary>Stops the story when the app refused something it should have done.</summary>
    public static void Require(bool succeeded, string refusal)
    {
        if (!succeeded)
            throw new InvalidOperationException(refusal);
    }

    /// <summary>One of the companies the association deals with, for what happens there without the app.</summary>
    public T Outside<T>() where T : class, IPretendVendor => app.Services.GetRequiredService<T>();

    /// <summary>The app survives most errors of another company, so a call the demo can't answer would go unnoticed.</summary>
    public void RequireAnswered()
    {
        var failed = app.Services.GetServices<IPretendVendor>().Select(v => v.NotUnderstood).FirstOrDefault(what => what is not null);
        Require(failed is null, failed ?? "");
    }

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
    /// records them as the one who did it. The first time on a day also counts as signing in.
    /// </summary>
    public async Task<T> AsAsync<T>(Person person, Func<IServiceProvider, Task<T>> act)
    {
        try
        {
            return await app.AsAsync(person, async services =>
            {
                if (!_lastSeen.TryGetValue(person.Id, out var seen) || seen != Today)
                {
                    await services.GetRequiredService<IUserWrite>().RecordSignInAsync(person.Id);
                    _lastSeen[person.Id] = Today;
                }

                return await act(services);
            });
        }
        finally
        {
            await FinishRunsAsync();
        }
    }

    public Task AsAsync(Person person, Func<IServiceProvider, Task> act) => AsAsync(person, async services =>
    {
        await act(services);
        return true;
    });

    /// <summary>What somebody does before they have an account.</summary>
    public async Task<T> AsVisitorAsync<T>(Func<IServiceProvider, Task<T>> act)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await act(scope.ServiceProvider);
    }

    /// <summary>Sends what waits, and returns where the link to <paramref name="page"/> in the last mail to <paramref name="address"/> goes.</summary>
    public async Task<string> LinkInMailAsync(string address, string page)
    {
        await RunJobAsync("email-outbox-process");
        var letter = app.Services.GetRequiredService<PretendPostOffice>().LastTo(address)
            ?? throw new InvalidOperationException($"No mail reached {address}.");
        using var mail = await new HtmlParser().ParseDocumentAsync(letter.Html);
        var link = mail.QuerySelector($"a[href*='{page}']")?.GetAttribute("href")
            ?? throw new InvalidOperationException($"The mail \"{letter.Subject}\" to {address} has no link to {page}.");
        return new Uri(link).PathAndQuery;
    }

    /// <summary>Remembers as <paramref name="mail"/> what only that link has: the app itself keeps no more than a hash.</summary>
    public async Task KeepLinkAsync(string mail, string address, string page)
    {
        var link = await LinkInMailAsync(address, page);
        Cast.AddLink(mail, Uri.UnescapeDataString(link[page.Length..].Split('?')[0]));
    }

    /// <summary>What the app does on its own: a nightly job, an import.</summary>
    public async Task AsAppAsync(string job, Func<IServiceProvider, Task> act)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter(job);
        await act(scope.ServiceProvider);
        await FinishRunsAsync();
    }

    /// <summary>Runs the scheduled job <paramref name="id"/> now, as its clock would, so /Cron shows the run too.</summary>
    public async Task RunJobAsync(string id)
    {
        var run = await TryJobAsync(id);
        Require(run.Result == CronRunResult.Succeeded, $"The job {id} failed: {run.ErrorType}.");
    }

    /// <summary>For a job that may fail, because the service it asks isn't there.</summary>
    public async Task<CronRunRow> TryJobAsync(string id)
    {
        var job = app.Services.GetRequiredService<CronJobs>().FindRunnable(id)
            ?? throw new InvalidOperationException($"The app has no job {id}.");
        await FinishRunsAsync();
        Require(app.Services.GetRequiredService<CronRunner>().TryStart(job, CronRunTrigger.Schedule) is not null, $"The job {id} was still running.");
        await FinishRunsAsync();

        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ICronService>().GetJobRunsAsync(id))?.Job.LastRun
            ?? throw new InvalidOperationException($"The job {id} left no run.");
    }

    /// <summary>
    /// Waits for what the app does after it answered, mostly mail, so it happens on the story's day and never meets the
    /// next scene halfway. Twice, because delivering a ticket starts the mail run.
    /// </summary>
    public async Task FinishRunsAsync()
    {
        var runner = app.Services.GetRequiredService<CronRunner>();
        await runner.WaitForRunsAsync(CancellationToken.None);
        await runner.WaitForRunsAsync(CancellationToken.None);
    }

    public void Dispose()
    {
        foreach (var browser in _browsers.Values)
            browser.Dispose();
    }
}
