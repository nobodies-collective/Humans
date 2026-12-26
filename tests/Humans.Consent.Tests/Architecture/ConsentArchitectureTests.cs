using AwesomeAssertions;
using Humans.Consent.Contracts;
using Humans.Consent.Services;
using Humans.Base;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NodaTime;
using NSubstitute;
using Humans.Users.Contracts;

namespace Humans.Consent.Tests.Architecture;

/// <summary>
/// <c>consent_records</c> is append-only (database triggers reject UPDATE/DELETE). The caching
/// decorators own all cache state; <see cref="LegalDocumentSyncService"/> is the sole writer for
/// <c>consent_legal_documents</c>/<c>consent_document_versions</c> and evicts its decorator directly after each write.
/// </summary>
public sealed class ConsentArchitectureTests
{
    /// <summary>
    /// <see cref="IConsentManagement"/> and <see cref="IConsentService"/> resolve to one singleton from
    /// the production <c>Section.Register</c>, not a test-built mirror of it.
    /// </summary>
    [HumansFact]
    public void ConsentInterfaces_Resolved_AreSameSingleton()
    {
        var services = new ServiceCollection();
        // The section registers against the host's baseline; the caching
        // singletons only need logging, a clock and Users' singleton IUserService to construct.
        services.AddLogging();
        services.AddSingleton(Substitute.For<IClock>());
        services.AddSingleton(Substitute.For<IUserService>());

        new Section().Register(services, new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();

        var fromManagement = provider.GetRequiredService<IConsentManagement>();
        var fromPublic = provider.GetRequiredService<IConsentService>();

        fromManagement.Should().BeOfType<CachingConsentService>(
            because: "the cache decorator is the section's public face");
        ReferenceEquals(fromManagement, fromPublic).Should().BeTrue(
            because: "both interfaces must expose the same singleton so the cache is shared");
    }

    [HumansFact]
    public void SectionTypes_Localization_UsesOwnResourceSet()
    {
        // This section keeps its own translation file; a type asking for a third gets the key
        // name back instead of the text. SharedResource stays allowed for the Nav_Consents link.
        var allowed = new[] { typeof(ConsentResource), typeof(SharedResource) };
        var localizers = typeof(Section).Assembly.GetTypes()
            .SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters()
                .Where(p => p.ParameterType.IsGenericType
                         && p.ParameterType.GetGenericTypeDefinition() == typeof(IStringLocalizer<>))
                .Select(p => (Type: t, Marker: p.ParameterType.GetGenericArguments()[0]))))
            .ToList();
        localizers.Should().NotBeEmpty("the section's types take localizers; finding none means they are injected some other way now");

        var offenders = localizers
            .Where(x => !allowed.Contains(x.Marker))
            .Select(x => $"{x.Type.FullName} takes IStringLocalizer<{x.Marker.Name}>")
            .Order(StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty(
            because: "the section's copy lives in ConsentResource and Nav_Consents in "
                   + "SharedResource; resolving a key through any third set renders the key "
                   + "itself and no error");
    }
}
