using AwesomeAssertions;
using Humans.Google.Services.Workspace;
using Humans.Google.Tests.Infrastructure;

namespace Humans.Google.Tests.Architecture;

/// <summary>
/// <see cref="IWorkspaceUserDirectoryClient"/> is the connector every Google SDK call for
/// Workspace accounts goes through: it must sit in the connector namespace, where
/// <see cref="GoogleWorkspaceSyncBridgeArchitectureTests"/> checks that it names no SDK type.
/// </summary>
public class GoogleWorkspaceUserArchitectureTests
{
    [HumansFact]
    public void IWorkspaceUserDirectoryClient_LivesInTheConnectorNamespace()
    {
        typeof(IWorkspaceUserDirectoryClient).Namespace
            .Should().Be(GoogleSdkContainment.ConnectorNamespace,
                because: "connector interfaces sit with their SDK-touching implementations, which is the section's Google-SDK boundary since the G5 move");
    }
}
