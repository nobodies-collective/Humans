using Humans.Settings.Contracts;

namespace Humans.Store.Tests;

/// <summary>The events the fixtures' orders and products belong to.</summary>
internal static class StoreTestEvents
{
    public static readonly EventSettingsInfo Active = BurnFixtures.Burn(year: 2026);

    public static readonly EventSettingsInfo LastYear = BurnFixtures.Burn(year: 2025);
}
