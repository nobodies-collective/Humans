using AwesomeAssertions;
using Humans.Google.Services.Workspace;
using Humans.Google.Tests.Infrastructure;

namespace Humans.Google.Tests.Architecture;

/// <summary>
/// <see cref="ITeamResourceGoogleClient"/> must sit in the connector namespace, where
/// <see cref="GoogleWorkspaceSyncBridgeArchitectureTests"/> checks that it names no SDK type.
/// </summary>
public class TeamResourceArchitectureTests
{
    [HumansFact]
    public void ITeamResourceGoogleClient_LivesInTheConnectorNamespace()
    {
        typeof(ITeamResourceGoogleClient).Namespace
            .Should().Be(GoogleSdkContainment.ConnectorNamespace,
                because: "connector interfaces sit with their SDK-touching implementations, which is the section's Google-SDK boundary since the G5 move");
    }
}
