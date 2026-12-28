using System.Net;
using AwesomeAssertions;
using Humans.MailerLite.Services;
using Humans.MailerLite.Services.MailerLite;
using Humans.Users.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Humans.MailerLite.Tests.Services;

/// <summary>What erasing a person does with and without an API key, over the real client as the app wires it.</summary>
public sealed class MailerLiteErasureKeyTests
{
    private const string Address = "erased@example.org";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly RefusingMailerLite _mailerLite = new();
    private readonly CapturingLogger<MailerLiteClient> _log = new();

    [HumansTheory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public async Task Erase_NoKeyOutsideProduction_SendsNothing(string environment)
    {
        await EraseAsync("", environment);

        _mailerLite.Requests.Should().BeEmpty();
        _log.Entries.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Erase_NoKeyInProduction_Stops()
    {
        var erase = () => EraseAsync(" ", "Production");

        (await erase.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*MailerLite:ApiKey*")
            .Which.Message.Should().NotContain(Address);
        _mailerLite.Requests.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Erase_KeyRefused_Stops(string environment)
    {
        var erase = () => EraseAsync("revoked", environment);

        (await erase.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _mailerLite.Requests.Should().ContainSingle();
    }

    private async Task EraseAsync(string apiKey, string environment)
    {
        var users = Substitute.For<IUserService>();
        users.GetRawUserInfoAsync(_userId, Arg.Any<CancellationToken>()).Returns(UserInfoFixtures.FromUser(new User { Id = _userId },
            [new UserEmail { Id = Guid.NewGuid(), UserId = _userId, Email = Address, IsVerified = true, IsPrimary = true }]));
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(environment);

        var services = new ServiceCollection();
        new Section().Register(services, new ConfigurationBuilder().Build());
        // Last word on the key, whatever this machine's MAILERLITE_API_KEY says.
        services.PostConfigure<MailerLiteOptions>(o => o.ApiKey = apiKey);
        services.AddSingleton(users);
        services.AddSingleton(host);
        services.AddSingleton<NodaTime.IClock>(NodaTime.SystemClock.Instance);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(new OneLogProvider(_log)));
        services.AddHttpClient(MailerLiteClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _mailerLite);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<MailerLiteGdprContributor>().EraseForUserAsync(_userId, CancellationToken.None);
    }

    private sealed class RefusingMailerLite : HttpMessageHandler
    {
        public List<Uri?> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }
    }

    private sealed class OneLogProvider(ILogger log) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => log;

        public void Dispose()
        {
        }
    }
}
