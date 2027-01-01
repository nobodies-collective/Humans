using System.Runtime.CompilerServices;
using Humans.DemoData.Agent;
using Humans.DemoData.Surveys;
using Humans.LLMs.Contracts;
using Humans.LLMs.Services.Anthropic;
using Humans.Surveys.Services.WordingCheck;
using NodaTime;
using NodaTime.Testing;

namespace Humans.DemoData.Host;

/// <summary>
/// Stands in for the company behind the assistant. It knows the answers in <see cref="AgentPlans"/>, has an
/// <see cref="SurveyPlans.Opinion"/> about one survey and knows nothing else. It says so to whoever tries the chat in an
/// open demo.
/// </summary>
/// <param name="clock">In a story, thinking takes time on it.</param>
internal sealed class PretendAssistant(IClock clock) : IAnthropicClient
{
    private const string Unknown =
        "This is a demo, so I only know the questions people asked in it. Try “Is there drinking water on site?” or “¿Puedo cambiar el nombre de mi entrada?”.";

    public async IAsyncEnumerable<LLMStreamEvent> StreamAsync(LLMRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;

        // Something that reads forms and names instead of talking to people.
        if (request.JsonOutputSchema is { } shape)
        {
            var draft = SurveyPlans.All.Single(s => s.Key is "next").Questions[^1].Prompt["en"];
            if (shape is not WordingCheckPrompt.Schema || !request.Messages[^1].Text!.Contains(draft, StringComparison.Ordinal))
            {
                yield return Broken();
                yield break;
            }

            yield return new LLMStreamEvent(SurveyPlans.Opinion, null, null);
            yield return new LLMStreamEvent(null, null, Used(2600, SurveyPlans.Opinion.Length / 3, "end_turn"));
            yield break;
        }

        var asked = request.Messages.Select((message, i) => (message, i)).Last(m => string.Equals(m.message.Role, "user", StringComparison.Ordinal));
        // The app writes what it knows about the person above the question.
        var question = asked.message.Text![(asked.message.Text!.LastIndexOf("\n\n", StringComparison.Ordinal) + 2)..];
        var turn = AgentPlans.ByQuestion.GetValueOrDefault(question);
        var looksUp = turn is { Lookups.Length: > 0 } && asked.i == request.Messages.Count - 1;
        Think(looksUp ? 1400 : 1900 + (turn?.Answer.Length ?? 0) * 12);

        if (turn is { Breaks: true })
        {
            yield return Broken();
            yield break;
        }

        if (looksUp)
        {
            foreach (var (lookup, i) in turn!.Lookups.Select((lookup, i) => (lookup, i)))
                yield return new LLMStreamEvent(null, new LLMToolCall($"lookup-{i}", lookup.Tool, lookup.Arguments), null);
            yield return new LLMStreamEvent(null, null, Used(1450 + question.Length, 60 * turn.Lookups.Length, "tool_use"));
            yield break;
        }

        var answer = turn?.Answer ?? Unknown;
        yield return new LLMStreamEvent(answer, null, null);
        yield return new LLMStreamEvent(null, null, Used(1450 + question.Length + request.Messages.Count * 240, answer.Length / 3, "end_turn"));
    }

    public Task<int> CountTokensAsync(string model, string text, CancellationToken cancellationToken = default) => Task.FromResult(text.Length / 4);

    /// <summary>The company's bill so far this month, a few hours behind as theirs is.</summary>
    public Task<LLMCost> GetCostAsync(Instant since, CancellationToken cancellationToken = default) =>
        Task.FromResult(new LLMCost(38.25m, clock.GetCurrentInstant() - Duration.FromHours(3)));

    private static LLMStreamEvent Broken() => new(null, null, Used(0, 0, "error"), Failure: new LLMFailure(OutOfCredit: false, "overloaded_error"));

    private static LLMUsage Used(int read, int wrote, string stopped) => new(read, wrote, read == 0 ? 0 : 38200, 0, stopped);

    private void Think(int milliseconds)
    {
        if (clock is FakeClock story)
            story.Advance(Duration.FromMilliseconds(milliseconds));
    }
}
