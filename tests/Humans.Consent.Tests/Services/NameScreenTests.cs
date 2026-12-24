using AwesomeAssertions;
using Humans.Consent.Services;
using Xunit;

namespace Humans.Consent.Tests.Services;

public sealed class NameScreenTests
{
    private static readonly NameScreen Screen = new(["Zélda Quux", "O'Grumble", " - "]);

    [HumansTheory]
    [InlineData("Zelda", "QUUX")]
    [InlineData("Quux", "Zélda")]
    [InlineData("Zelda Maria", "Quux Blorp")]
    [InlineData("ZeldaQ", "uux")]
    [InlineData("Ana", "O’Grumble")]
    public void Check_HeldName_IsHoldList(string first, string last) =>
        Screen.Check(first, last).Should().Be(NameConcern.HoldList);

    [HumansTheory]
    [InlineData("Daffy", "Duck", nameof(NameConcern.Fictional))]
    [InlineData("Wonder", "Woman", nameof(NameConcern.Fictional))]
    [InlineData("Super", "Man", nameof(NameConcern.Fictional))]
    [InlineData("No", "thank you", nameof(NameConcern.NotAName))]
    [InlineData("N/A", "Blorp", nameof(NameConcern.NotAName))]
    [InlineData("Test", "Blorp", nameof(NameConcern.NotAName))]
    [InlineData("A", "B", nameof(NameConcern.Unlikely))]
    [InlineData("Ana", ".", nameof(NameConcern.Unlikely))]
    [InlineData("Ana", "Blorp7", nameof(NameConcern.Unlikely))]
    [InlineData("Aaaa", "Blorp", nameof(NameConcern.Unlikely))]
    [InlineData("Blorp", "blorp", nameof(NameConcern.Unlikely))]
    [InlineData("Sdfghjk", "Blorp", nameof(NameConcern.Unlikely))]
    public void Check_FakeName_NamesTheConcern(string first, string last, string expected) =>
        Screen.Check(first, last).ToString().Should().Be(expected);

    /// <summary>Shapes real people have: short, hyphenated, particled, non-Latin, typed with odd apostrophes.</summary>
    [HumansTheory]
    [InlineData("Zelda", "Blorp")]
    [InlineData("Na", "Ng")]
    [InlineData("M. Carmen", "de la O")]
    [InlineData("Anne-Marie", "D´Arc")]
    [InlineData("Mª José", "Muñoz")]
    [InlineData("明", "李")]
    [InlineData("Олена", "Щур")]
    [InlineData("Jan", "Smrž")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void Check_PlausibleName_IsNotMarked(string? first, string? last) =>
        Screen.Check(first, last).Should().BeNull();
}
