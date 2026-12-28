using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Humans.Base.Configuration;

/// <summary>
/// IConfiguration reads that register each key in the ConfigurationRegistry. Use these instead of raw
/// <c>configuration[]</c> / <c>GetValue</c> calls, or the key never reaches the admin Configuration page.
/// </summary>
public static class ConfigurationExtensions
{
    /// <summary>
    /// True only when the host names an environment and it is not Production. A section's <c>Register</c> gets no
    /// <see cref="IHostEnvironment"/>, so development-only registrations ask this; a missing name counts as Production.
    /// </summary>
    public static bool IsNonProductionHost(this IConfiguration configuration)
    {
        var environmentName = configuration[HostDefaults.EnvironmentKey];
        return !string.IsNullOrWhiteSpace(environmentName)
            && !string.Equals(environmentName, Environments.Production, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Registers the key as required. Null if not set.</summary>
    public static string? GetRequiredSetting(
        this IConfiguration configuration,
        ConfigurationRegistry registry,
        string key,
        string section,
        bool isSensitive = false,
        CredentialSetup? setup = null)
    {
        return GetSetting(configuration, registry, key, section, isSensitive, ConfigurationImportance.Critical, setup);
    }

    /// <summary>Registers the key as optional. Null if not set.</summary>
    public static string? GetOptionalSetting(
        this IConfiguration configuration,
        ConfigurationRegistry registry,
        string key,
        string section,
        bool isSensitive = false,
        ConfigurationImportance importance = ConfigurationImportance.Optional,
        CredentialSetup? setup = null)
    {
        return GetSetting(configuration, registry, key, section, isSensitive, importance, setup);
    }

    /// <summary>Registers the key and returns its typed value, or the default.</summary>
    public static T GetSettingValue<T>(
        this IConfiguration configuration,
        ConfigurationRegistry registry,
        string key,
        string section,
        T defaultValue,
        bool isSensitive = false,
        ConfigurationImportance importance = ConfigurationImportance.Optional)
    {
        var value = configuration.GetValue(key, defaultValue);
        var rawValue = configuration[key];
        var isSet = !string.IsNullOrEmpty(rawValue);

        registry.Register(new ConfigurationEntry
        {
            Section = section,
            Key = key,
            IsSensitive = isSensitive,
            Importance = importance,
            IsSet = isSet,
            Value = isSet ? rawValue : defaultValue?.ToString(),
        });

        return value!;
    }

    private static string? GetSetting(
        IConfiguration configuration,
        ConfigurationRegistry registry,
        string key,
        string section,
        bool isSensitive,
        ConfigurationImportance importance,
        CredentialSetup? setup)
    {
        var value = configuration[key];
        var isSet = !string.IsNullOrEmpty(value);

        registry.Register(new ConfigurationEntry
        {
            Section = section,
            Key = key,
            IsSensitive = isSensitive,
            Importance = importance,
            IsSet = isSet,
            Value = value,
            Setup = setup,
        });

        return value;
    }
}
