using AwesomeAssertions;
using Humans.Users.Contracts;
using Humans.Users.Data;
using Humans.Base;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Configuration;
using Humans.Users.Services;

namespace Humans.Users.Tests.Architecture;

public class UserArchitectureTests
{
    [HumansFact]
    public void UserInterfaces_Resolved_ShareOneSingleton()
    {
        // The real section registration: the same CachingUserService singleton
        // must back every interface key, or a "user changed" refresh from
        // the interceptor or Users' own services misses the cache owner.
        var services = new ServiceCollection();
        new Section().Register(services, new ConfigurationBuilder().Build());
        services.AddLogging();

        using var provider = services.BuildServiceProvider();

        var fromManagement = provider.GetRequiredService<IUserManagement>();
        var fromRead = provider.GetRequiredService<IUserService>();
        var fromWrite = provider.GetRequiredService<IUserWrite>();
        var fromRefresher = provider.GetRequiredService<IUserInfoSliceRefresher>();
        var concrete = provider.GetRequiredService<CachingUserService>();

        ReferenceEquals(fromManagement, concrete).Should().BeTrue();
        ReferenceEquals(fromRead, concrete).Should().BeTrue();
        ReferenceEquals(fromWrite, concrete).Should().BeTrue();
        ReferenceEquals(fromRefresher, concrete).Should().BeTrue();
    }

    [HumansFact]
    public void SectionTypes_Localize_UseOwnResourceSet()
    {
        // SharedResource stays allowed: the Common_/Validation_/Admin_/Todo_/Application*_
        // prefixes are rendered by other sections too.
        // Any third set resolves to nothing and shows the key name instead of the text.
        var allowed = new[] { typeof(UsersResource), typeof(SharedResource) };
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
            because: "Users copy lives in UsersResource and the left-behind shared prefixes in "
                   + "SharedResource; resolving a key through any third set renders the key "
                   + "itself and no error");
    }
}
