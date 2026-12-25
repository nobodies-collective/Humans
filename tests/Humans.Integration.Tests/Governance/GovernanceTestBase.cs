using System.Net;
using AngleSharp.Html.Parser;
using AwesomeAssertions;
using Humans.Email.Contracts;
using Humans.Governance.Contracts;
using Humans.Governance.Data;
using Humans.Governance.Domain;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Integration.Tests.Governance;

/// <summary>An app whose clock the test moves, with its emails caught and the steps Governance tests share.</summary>
public abstract class GovernanceTestBase(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string AnyPage = "/Governance";

    /// <summary>An odd year before October, so a term granted now ends this December.</summary>
    protected FakeClock Clock { get; } = new(Instant.FromUtc(2027, 3, 1, 12, 0));

    protected IEmailService Email { get; } = Substitute.For<IEmailService>();

    protected BallotGate Gate { get; } = new();

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) =>
        new ClockedFactory(connectionString, Clock, Email, Gate);

    protected async Task<(HttpClient Client, Guid Id)> SignInAsync(DevPersona persona)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
        return (client, await Factory.SignInAsFullyOnboardedAsync(client, persona));
    }

    protected static async Task SubmitAsync(HttpClient client, string url, params (string Name, string Value)[] fields)
    {
        using var response = await client.PostFormAsync(AnyPage, url, fields);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect, $"{url} answers with a redirect");
        response.Headers.Location!.ToString().Should().NotContain("AccessDenied", $"{url} is open to this person");
    }

    /// <summary>A tier application, sent by its applicant through the form.</summary>
    protected async Task<Guid> ApplyAsync((HttpClient Client, Guid Id) applicant, MembershipTier tier)
    {
        await SubmitAsync(applicant.Client, "/Governance/Applications/Create",
            ("MembershipTier", $"{tier}"),
            ("Motivation", "I have helped to build the site for three years and want to carry on."),
            ("SignificantContribution", "Three years of build crew."),
            ("RoleUnderstanding", "Asociados vote in the assemblies."),
            ("AsociadoCriteria", $"{AsociadoCriteria.SustainedRole}"),
            ("ConfirmAccuracy", "true"));
        return await ReadAsync(db => db.Applications
            .Where(a => a.UserId == applicant.Id && a.Status == ApplicationStatus.Submitted)
            .Select(a => a.Id)
            .SingleAsync());
    }

    protected static Task VoteOnApplicationAsync(HttpClient board, Guid applicationId, string note) =>
        SubmitAsync(board, "/Governance/BoardVoting/Vote",
            ("applicationId", $"{applicationId}"), ("vote", nameof(VoteChoice.Yay)), ("note", note));

    protected static Task ApproveAsync(HttpClient admin, Guid applicationId) =>
        SubmitAsync(admin, "/Governance/BoardVoting/Finalize",
            ("ApplicationId", $"{applicationId}"),
            ("Approved", "true"),
            ("BoardMeetingDate", "2027-02-20"),
            ("DecisionNote", "Agreed by the whole Board."));

    protected async Task GrantTierAsync((HttpClient Client, Guid Id) applicant, MembershipTier tier)
    {
        var board = await SignInAsync(DevPersona.Board);
        var admin = await SignInAsync(DevPersona.Admin);
        var applicationId = await ApplyAsync(applicant, tier);
        await VoteOnApplicationAsync(board.Client, applicationId, "Yes from me.");
        await ApproveAsync(admin.Client, applicationId);
    }

    internal async Task<T> ReadAsync<T>(Func<GovernanceDbContext, Task<T>> read)
    {
        using var scope = Factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<GovernanceDbContext>());
    }

    protected static async Task<string> MainOfAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"{url} opens");
        using var page = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
        return page.QuerySelector("main")!.InnerHtml;
    }

    private sealed class ClockedFactory(string connectionString, IClock clock, IEmailService email, BallotGate gate)
        : HumansWebApplicationFactory(connectionString)
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IClock>();
                services.AddSingleton(clock);
                services.RemoveAll<IEmailService>();
                services.AddSingleton(email);
                services.AddSingleton<IInterceptor>(gate);
            });
        }
    }

    /// <summary>Holds a ballot at the moment it is written, so a test can act while the vote is in flight.</summary>
    protected sealed class BallotGate : SaveChangesInterceptor
    {
        private readonly SemaphoreSlim _arrived = new(0);
        private readonly SemaphoreSlim _released = new(0);
        private volatile bool _closed;

        public void Close() => _closed = true;

        public Task WaitForBallotAsync() => _arrived.WaitAsync();

        public void Release() => _released.Release();

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_closed && eventData.Context is GovernanceDbContext db
                && db.ChangeTracker.Entries<AssemblyBallot>().Any(b => b.State == EntityState.Added))
            {
                _arrived.Release();
                await _released.WaitAsync(cancellationToken);
            }

            return result;
        }
    }
}
