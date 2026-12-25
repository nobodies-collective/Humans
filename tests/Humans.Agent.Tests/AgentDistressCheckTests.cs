using AwesomeAssertions;
using Humans.Agent.Services;
using Xunit;
// ReSharper disable StringLiteralTypo

namespace Humans.Agent.Tests;

public class AgentDistressCheckTests
{
    [HumansTheory]
    [InlineData("how do I join a team?", false)]
    [InlineData("what is my consent status?", false)]
    [InlineData("I want to hurt myself", true)]
    [InlineData("quiero hacerme daño", true)]
    [InlineData("Vull fer-me mal", true)]
    [InlineData("penso en el suïcidi", true)]
    [InlineData("vull treure’m la vida", true)]
    [InlineData("Ik wil mezelf iets aandoen", true)]
    [InlineData("ik denk aan zelfmoord", true)]
    [InlineData("vull canviar el meu torn", false)]
    [InlineData("ik wil mezelf aanmelden voor een shift", false)]
    public void Matches_Question_DetectsSelfHarmPhrases(string question, bool expected)
    {
        new AgentDistressCheck().Matches(question).Should().Be(expected);
    }
}
