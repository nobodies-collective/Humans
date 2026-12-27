using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Auth.Contracts;
using Humans.Base.Constants;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Humans.Integration.Tests.Controllers;

public sealed partial class BackdoorLogsTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string KeysPage = "/Backdoor";

    [HumansFact(Timeout = 60000)]
    public async Task Logs_OwnerLosesRole_RefusedUntilRestored()
    {
        var adminId = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
        await Client.PostFormAsync(KeysPage, $"{KeysPage}/Create", ("ownerUserId", adminId.ToString()), ("label", "logs"));
        using var app = Factory.CreateClient();
        app.DefaultRequestHeaders.Add("X-Api-Key", NewKey().Match(await Client.GetStringAsync(KeysPage)).Groups["key"].Value.Trim());
        Factory.Services.GetRequiredService<ILogger<BackdoorLogsTests>>().LogWarning("The generator is out of fuel");
        (await app.GetStringAsync("/api/backdoor/logs")).Should().Contain("The generator is out of fuel");
        using var scope = Factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<ISystemRoleWrite>();

        ActAs(scope.ServiceProvider, adminId);
        await roles.RevokeAllActiveAsync(adminId);
        using var refused = await app.GetAsync("/api/backdoor/logs");
        await roles.AssignRoleAsync(adminId, RoleNames.Admin, adminId);
        using var restored = await app.GetAsync("/api/backdoor/logs");

        refused.IsSuccessStatusCode.Should().BeFalse("a key works only while its owner may have one (Backdoor-3)");
        (await refused.Content.ReadAsStringAsync()).Should().NotContain("out of fuel");
        restored.StatusCode.Should().Be(HttpStatusCode.OK, "the same key works again when the role is back (Backdoor-3)");
    }

    [GeneratedRegex("user-select-all[^>]*>(?<key>[^<]+)<", RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex NewKey();
}
