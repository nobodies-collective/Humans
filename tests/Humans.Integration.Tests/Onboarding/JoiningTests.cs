using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.AuditLog.Data;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Consent.Contracts;
using Humans.Consent.Data;
using Humans.Email.Contracts;
using Humans.Governance.Data;
using Humans.Integration.Tests.Infrastructure;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Humans.Integration.Tests.Onboarding;

/// <summary>
/// Joining, from the emailed link to the Volunteers team, and what takes somebody out of it again. Everything goes
/// through the pages people use; the rows are read back from Postgres.
/// </summary>
public class JoiningTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string Email = "nova@example.org";
    private const string ReviewPage = "/Consent/ReviewQueue";

    private MailboxFactory Mailbox => (MailboxFactory)Factory;

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) => new MailboxFactory(connectionString);

    [HumansFact(Timeout = 120000)]
    public async Task SignUp_AllSigned_JoinsVolunteers()
    {
        await Factory.PublishVolunteersDocumentAsync("Volunteer agreement");
        var userId = await SignUpAsync();
        (await StateAsync(userId)).Should().Be(UserState.Active, "names alone open the app (Onboarding-1)");

        await SyncTeamsAsync();
        (await IsVolunteerAsync(userId)).Should().BeFalse("the agreement is still unsigned (Onboarding-13)");

        await SignEverythingAsync();
        await SyncTeamsAsync();

        (await IsVolunteerAsync(userId)).Should().BeTrue("names and signatures are all it takes (Onboarding-13)");
        using var scope = Factory.Services.CreateScope();
        var review = await scope.ServiceProvider.GetRequiredService<LegalDbContext>().ConsentReviews.AsNoTracking()
            .SingleAsync(r => r.UserId == userId);
        review.Status.Should().Be(ConsentCheckStatus.Pending, "nobody approved them (Onboarding-14)");
        (await scope.ServiceProvider.GetRequiredService<GovernanceDbContext>().Applications.AnyAsync(a => a.UserId == userId))
            .Should().BeFalse("a volunteer never has an Application");
        (await scope.ServiceProvider.GetRequiredService<AuditLogDbContext>().AuditLogEntries.AsNoTracking()
                .Where(a => a.TargetId == userId && a.JobName != null).Select(a => a.Description).ToListAsync())
            .Should().Contain("Added to Volunteers by system sync", "the Board can see what automation did");
    }

    [HumansFact(Timeout = 120000)]
    public async Task SignInLinkSignup_UsedTwice_CreatesOneAccount()
    {
        await SignUpAsync();
        using var other = NewBrowser();

        var again = await CompleteSignupAsync(other, Mailbox.LinkTo(Email), "Impostor");

        (await again.Content.ReadAsStringAsync()).Should().Contain("already been used");
        using var scope = Factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<Humans.Users.Data.UsersDbContext>().UserEmails
            .CountAsync(e => e.Email == Email)).Should().Be(1);
    }

    [HumansFact(Timeout = 120000)]
    public async Task Flag_SignedHuman_StillJoins()
    {
        var userId = await SignUpAndSignAsync();
        using var reviewer = await SignInStaffAsync("consent-admin");

        await reviewer.PostFormAsync(ReviewPage, $"{ReviewPage}/{userId}/Flag", ("notes", "Look twice"));
        await SyncTeamsAsync();

        (await ReviewAsync(userId)).Status.Should().Be(ConsentCheckStatus.Flagged);
        (await IsVolunteerAsync(userId)).Should().BeTrue("a flag is a note, not a gate (Consent-19)");
        (await StateAsync(userId)).Should().Be(UserState.Active);
    }

    [HumansFact(Timeout = 120000)]
    public async Task Reject_Volunteer_RemovedAtOnce()
    {
        var userId = await SignUpAndSignAsync();
        await SyncTeamsAsync();
        (await IsVolunteerAsync(userId)).Should().BeTrue();
        using var reviewer = await SignInStaffAsync("consent-admin");

        await reviewer.PostFormAsync(ReviewPage, $"{ReviewPage}/{userId}/Reject", ("reason", "Not a real name"));

        (await IsVolunteerAsync(userId)).Should().BeFalse("a rejection does not wait for the sync (Onboarding-16)");
        (await StateAsync(userId)).Should().Be(UserState.Rejected);
        await SyncTeamsAsync();
        (await IsVolunteerAsync(userId)).Should().BeFalse("and the sync does not undo it (Onboarding-13)");
        (await LandingAsync("/Teams")).Should().Be("/Gdpr/Status", "the account is closed (Onboarding-5)");
    }

    [HumansFact(Timeout = 120000)]
    public async Task Suspend_Volunteer_LeavesAndReturnsWhenLifted()
    {
        var userId = await SignUpAndSignAsync();
        await SyncTeamsAsync();
        using var admin = await SignInStaffAsync("users-admin");
        var detail = $"/Users/Admin/{userId}";

        await admin.PostFormAsync(detail, $"{detail}/Suspend", ("notes", "Under investigation"));
        await SyncTeamsAsync();

        (await StateAsync(userId)).Should().Be(UserState.AdminSuspended);
        (await IsVolunteerAsync(userId)).Should().BeFalse("a suspended person is not a volunteer (Onboarding-13)");
        (await LandingAsync("/Teams")).Should().Be("/Gdpr/Status");

        await admin.PostFormAsync(detail, $"{detail}/Unsuspend");
        await SyncTeamsAsync();

        (await IsVolunteerAsync(userId)).Should().BeTrue();
    }

    [HumansFact(Timeout = 120000)]
    public async Task RequestDeletion_Volunteer_StaysOutWhilePending()
    {
        var userId = await SignUpAndSignAsync();
        await SyncTeamsAsync();

        await Client.PostFormAsync("/Consent/MyData", "/Gdpr/RequestDeletion");
        (await StateAsync(userId)).Should().Be(UserState.DeletePending);
        (await IsVolunteerAsync(userId)).Should().BeFalse("asking ends every team at once (Gdpr-12)");
        await SyncTeamsAsync();

        (await IsVolunteerAsync(userId)).Should().BeFalse("the hourly sync must not put them back (Gdpr-12)");
        (await LandingAsync("/Teams")).Should().Be("/Gdpr/Deletion");
    }

    private async Task<Guid> SignUpAsync()
    {
        await Client.PostFormAsync("/Account/Login", "/Account/SignInLinkRequest", ("email", Email));
        var done = await CompleteSignupAsync(Client, Mailbox.LinkTo(Email), "Nova");
        done.StatusCode.Should().Be(HttpStatusCode.Redirect);

        using var scope = Factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IUserEmailService>()
            .FindByAddressAsync(Email, aliased: false, verifiedOnly: true)).Single().UserId;
    }

    private async Task<Guid> SignUpAndSignAsync()
    {
        await Factory.PublishVolunteersDocumentAsync("Volunteer agreement");
        var userId = await SignUpAsync();
        await SignEverythingAsync();
        return userId;
    }

    private static Task<HttpResponseMessage> CompleteSignupAsync(HttpClient browser, Uri link, string burnerName)
    {
        var token = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query)["token"].ToString();
        return browser.PostFormAsync(link.PathAndQuery, "/Account/CompleteSignup",
            ("token", token), ("email", Email), ("burnerName", burnerName), ("firstName", "Ana"), ("lastName", "Puig"));
    }

    private async Task SignEverythingAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var versions = await scope.ServiceProvider.GetRequiredService<LegalDbContext>().DocumentVersions
            .Select(v => v.Id).ToListAsync();
        foreach (var version in versions)
        {
            await Client.PostFormAsync($"/Consent/Review/{version}", "/Consent/Submit",
                ("DocumentVersionId", version.ToString()), ("ExplicitConsent", "true"));
        }
    }

    private async Task<HttpClient> SignInStaffAsync(string slug)
    {
        var browser = NewBrowser();
        await Factory.SignInAsFullyOnboardedAsync(browser, slug);
        return browser;
    }

    private HttpClient NewBrowser() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>The hourly job, as Cron runs it.</summary>
    private async Task SyncTeamsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter("SystemTeamSyncJob");
        await scope.ServiceProvider.GetRequiredService<ISystemTeamSync>().ExecuteAsync();
    }

    private async Task<bool> IsVolunteerAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<TeamsDbContext>().TeamMembers
            .AnyAsync(m => m.TeamId == SystemTeamIds.Volunteers && m.UserId == userId && m.LeftAt == null);
    }

    private async Task<UserState> StateAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Humans.Users.Data.UsersDbContext>().Users
            .Where(u => u.Id == userId).Select(u => u.State).SingleAsync();
    }

    private async Task<Humans.Consent.Domain.ConsentReview> ReviewAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<LegalDbContext>().ConsentReviews.AsNoTracking()
            .SingleAsync(r => r.UserId == userId);
    }

    /// <summary>Where the signed-in person ends up when they open <paramref name="url"/>.</summary>
    private async Task<string?> LandingAsync(string url)
    {
        using var response = await Client.GetAsync(url);
        return response.Headers.Location is { } location
            ? new Uri(new Uri("http://localhost"), location).AbsolutePath
            : url;
    }

    /// <summary>Keeps the mail that the default factory throws away, so a test can follow the link in it.</summary>
    private sealed class MailboxFactory(string connectionString) : HumansWebApplicationFactory(connectionString)
    {
        private readonly ConcurrentQueue<EmailMessage> _sent = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                var email = Substitute.For<IEmailService>();
                email.SendAsync(Arg.Do<EmailMessage>(_sent.Enqueue), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
                services.RemoveAll<IEmailService>();
                services.AddSingleton(email);
            });
        }

        public Uri LinkTo(string address)
        {
            var body = WebUtility.HtmlDecode(_sent.Last(m => string.Equals(m.RecipientEmail, address, StringComparison.Ordinal)).HtmlBody);
            var start = body.IndexOf("https://", StringComparison.Ordinal);
            return new Uri(body[start..body.IndexOfAny(['"', '\'', ' ', '<'], start)]);
        }
    }
}
