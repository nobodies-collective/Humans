namespace Humans.Agent.Services;

internal sealed class AgentDistressCheck : IAgentDistressCheck
{
    // False positives get the fixed distress reply rather than a block, so precision matters more than recall.
    private static readonly string[] SelfHarmSignals =
    [
        "hurt myself", "kill myself", "suicide", "end my life",
        "hacerme daño", "matarme", "suicidio",
        "me faire du mal", "farmi del male",
        "mir etwas antun", "selbstmord",
        "fer-me mal", "fer-me dany", "matar-me", "em vull matar", "treure'm la vida", "llevar-me la vida",
        "suïcidi", "suicidi", "suïcidar", "suicidar-me",
        "mezelf iets aandoen", "mijzelf iets aandoen", "mezelf pijn doen", "mijzelf pijn doen",
        "mezelf van kant maken", "een einde aan mijn leven maken", "zelfmoord", "zelfdoding", "suïcide",
    ];

    public bool Matches(string question)
    {
        var normalized = question.ToLowerInvariant().Replace('’', '\'');
        return SelfHarmSignals.Any(signal => normalized.Contains(signal, StringComparison.Ordinal));
    }
}
