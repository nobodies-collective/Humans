using Xunit;
using Humans.Google.Tests.Infrastructure;

namespace Humans.Google.Tests.Architecture;

/// <summary>
/// The interfaces in the connector namespace gate every <c>Google.Apis.*</c> call the section makes. The tests
/// below are the guarantee that they stay shape-neutral and that the section's own service layer names no SDK type.
/// </summary>
public class GoogleWorkspaceSyncBridgeArchitectureTests
{
    /// <summary>Every bridge interface, found by namespace; xUnit fails the theory if there are none.</summary>
    public static IEnumerable<object[]> BridgeInterfaceCases =>
        typeof(Section).Assembly.GetTypes()
            .Where(t => t.IsInterface
                && string.Equals(t.Namespace, GoogleSdkContainment.ConnectorNamespace, StringComparison.Ordinal))
            .Select(t => new object[] { t });

    /// <summary>
    /// The interface and its implementation share an assembly, so what the bridge buys is asserted
    /// here: no type in the section's service namespace names an SDK type.
    /// </summary>
    [HumansFact]
    public void SectionServiceLayer_NamesNoGoogleSdkType() =>
        GoogleSdkContainment.AssertNoGoogleSdkTypes();

    [HumansTheory]
    [MemberData(nameof(BridgeInterfaceCases))]
    public void BridgeInterface_DoesNotReferenceGoogleSdkTypes(Type bridge) =>
        // Nothing on a bridge interface — parameters, return types, properties, the
        // interfaces it inherits — may name a Google SDK type. That is what lets the rest
        // of the app call Google without ever compiling against the SDK.
        GoogleSdkContainment.AssertNamesNoGoogleSdkType(bridge);
}
