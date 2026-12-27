using System.Net;
using AwesomeAssertions;
using Humans.AuditLog.Data;
using Humans.Auth.Contracts;
using Humans.Backdoor;
using Humans.Backdoor.Data;
using Humans.Backdoor.Jobs;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

/// <summary>"Sign in with Humans", from the Allow button to the day the app has to ask again, over the real token tables.</summary>
public sealed class BackdoorSignInTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string KeysPage = "/Backdoor";

    private MovedClock Clock => ((ClockFactory)Factory).Clock;

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) => new ClockFactory(connectionString);

    [HumansFact(Timeout = 60000)]
    public async Task Approve_App_IsAudited()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");

        await app.ConnectAsync();

        using var scope = Factory.Services.CreateScope();
        var connection = await scope.ServiceProvider.GetRequiredService<BackdoorDbContext>().OAuthConnections.SingleAsync();
        var entry = await scope.ServiceProvider.GetRequiredService<AuditLogDbContext>().AuditLogEntries
            .SingleAsync(a => a.Action == BackdoorAuditActions.BackdoorConnectionApproved.Name);
        entry.SubjectId.Should().Be(connection.Id, "a new connection is audited (Backdoor-11)");
        entry.TargetId.Should().Be(connection.UserId);
    }

    [HumansFact(Timeout = 60000)]
    public async Task Exchange_WrongVerifier_GivesNoToken()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");
        var code = await app.ApproveAsync(BackdoorApp.NewVerifier());

        using var response = await app.ExchangeAsync(code, BackdoorApp.NewVerifier());

        await ShouldRefuseAsync(response, "whoever intercepts a code cannot use it");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Exchange_CodeUsedTwice_StopsConnection()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");
        var verifier = BackdoorApp.NewVerifier();
        var code = await app.ApproveAsync(verifier);
        using var first = await app.ExchangeAsync(code, verifier);
        var tokens = await BackdoorApp.ReadTokensAsync(first);
        (await app.CallAsync(tokens.Access)).Should().Be(HttpStatusCode.OK);

        using var second = await app.ExchangeAsync(code, verifier);

        await ShouldRefuseAsync(second, "a code works once");
        (await app.CallAsync(tokens.Access)).Should().Be(HttpStatusCode.Unauthorized, "a reused code means it leaked");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Access_AfterHour_NeedsRenewal()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");
        var tokens = await app.ConnectAsync();

        Clock.Ahead = Duration.FromMinutes(61);

        (await app.CallAsync(tokens.Access)).Should().Be(HttpStatusCode.Unauthorized, "access lasts an hour (Backdoor-13)");
        using var renewed = await app.RefreshAsync(tokens.Refresh);
        (await app.CallAsync((await BackdoorApp.ReadTokensAsync(renewed)).Access)).Should().Be(HttpStatusCode.OK);
    }

    [HumansFact(Timeout = 60000)]
    public async Task Refresh_AfterMonth_NeedsSignIn()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");
        var tokens = await app.ConnectAsync();
        Clock.Ahead = Duration.FromDays(29);
        using var inTime = await app.RefreshAsync(tokens.Refresh);
        var renewed = await BackdoorApp.ReadTokensAsync(inTime);

        Clock.Ahead = Duration.FromDays(31);
        using var late = await app.RefreshAsync(renewed.Refresh);

        await ShouldRefuseAsync(late, "renewing does not stretch the 30 days (Backdoor-13)");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Revoke_OwnConnection_StopsAtOnce()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "volunteer");
        var tokens = await app.ConnectAsync();
        (await app.CallAsync(tokens.Access)).Should().Be(HttpStatusCode.OK);

        await app.PostFormAsync(KeysPage, $"{KeysPage}/Connections/{await ConnectionIdAsync()}/Revoke");

        (await app.CallAsync(tokens.Access)).Should().Be(HttpStatusCode.Unauthorized, "Backdoor-12");
        using var refreshed = await app.RefreshAsync(tokens.Refresh);
        await ShouldRefuseAsync(refreshed, "it must not come back on its own either");
    }

    [HumansFact(Timeout = 60000)]
    public async Task FindTools_RoleEnded_LosesItsTools()
    {
        using var app = await BackdoorApp.OpenAsync(Factory, "admin");
        var tokens = await app.ConnectAsync();
        (await ToolsAsync(app, tokens)).Should().Contain("team_manage");

        using (var scope = Factory.Services.CreateScope())
        {
            var admin = await scope.ServiceProvider.GetRequiredService<BackdoorDbContext>().OAuthConnections.SingleAsync();
            await scope.ServiceProvider.GetRequiredService<ISystemRoleWrite>().RevokeAllActiveAsync(admin.UserId);
        }

        (await ToolsAsync(app, tokens)).Should().Contain("| camps |")
            .And.NotContain("team_manage", "a connection has the rights its person has now (Backdoor-8, Backdoor-17)");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Prune_NextDay_DropsOnlyDeadConnection()
    {
        using var revoked = await BackdoorApp.OpenAsync(Factory, "volunteer");
        await revoked.ConnectAsync();
        await revoked.PostFormAsync(KeysPage, $"{KeysPage}/Connections/{await ConnectionIdAsync()}/Revoke");
        using var live = await BackdoorApp.OpenAsync(Factory, "coordinator");
        var tokens = await live.ConnectAsync();

        Clock.Ahead = Duration.FromHours(25);
        using (var scope = Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<BackdoorOAuthPruneJob>().ExecuteAsync();

        using var renewed = await live.RefreshAsync(tokens.Refresh);
        (await live.CallAsync((await BackdoorApp.ReadTokensAsync(renewed)).Access))
            .Should().Be(HttpStatusCode.OK, "a clean-up must not sign out a working app");
        using var after = Factory.Services.CreateScope();
        var db = after.ServiceProvider.GetRequiredService<BackdoorDbContext>();
        var left = await db.OAuthConnections.SingleAsync();
        left.Status.Should().Be("valid");
        (await db.OAuthTokens.AllAsync(t => t.ConnectionId == left.Id)).Should().BeTrue();
    }

    private static async Task<string> ToolsAsync(BackdoorApp app, BackdoorTokens tokens)
    {
        using var response = await app.FindToolsAsync(tokens.Access);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task<Guid> ConnectionIdAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<BackdoorDbContext>().OAuthConnections.Select(c => c.Id).SingleAsync();
    }

    private static async Task ShouldRefuseAsync(HttpResponseMessage response, string because)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, because);
        (await response.Content.ReadAsStringAsync()).Should().Contain("invalid_grant").And.NotContain("access_token\":");
    }

    private sealed class ClockFactory(string connectionString) : HumansWebApplicationFactory(connectionString)
    {
        public MovedClock Clock { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock).AddSingleton<IClock>(Clock));
        }
    }

    /// <summary>The real clock, moved forward for the app's own code and for the sign-in library alike.</summary>
    private sealed class MovedClock : TimeProvider, IClock
    {
        public Duration Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead.ToTimeSpan();

        public Instant GetCurrentInstant() => Instant.FromDateTimeOffset(GetUtcNow());
    }
}
