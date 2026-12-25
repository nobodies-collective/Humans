using AwesomeAssertions;
using Humans.Agent.Data;
using Humans.Agent.Domain;
using Humans.Agent.Services;
using Humans.Agent.Services.Demo;
using NodaTime;
using NodaTime.Testing;

namespace Humans.Agent.Tests;

public sealed class AgentDemoStoryTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2027, 1, 30, 12, 0);

    private readonly FakeDemoWorld _world = new();
    private readonly AgentDbContext _db = new(TestDbOptions.InMemory<AgentDbContext>());
    private readonly AgentRepository _repository;
    private readonly AgentDemoStory _story;

    public AgentDemoStoryTests()
    {
        var clock = new FakeClock(Now);
        _repository = new AgentRepository(_db, clock);
        _story = new AgentDemoStory(new AgentDemoWrites(_repository), clock);
    }

    public void Dispose() => _db.Dispose();

    [HumansFact]
    public async Task Tell_Crowd_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var conversations = await AllAsync();
        conversations.Should().HaveCountGreaterThan(25).And.OnlyContain(c => c.LastMessageAt < Now && c.MessageCount == c.Messages.Count);
        conversations.Select(c => c.Locale).Distinct(StringComparer.Ordinal).Should().BeEquivalentTo("en", "es", "de", "fr", "it", "ca");
        conversations.Should().Contain(c => c.LastMessageAt > Now - Duration.FromDays(1))
            .And.Contain(c => c.LastMessageAt < Now - Duration.FromDays(7));
        var recent = conversations.Where(c => c.StartedAt > Now - Duration.FromDays(7)).SelectMany(c => c.Messages).ToList();
        recent.Select(m => m.Outcome).OfType<string>().Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(
            AgentTurnOutcome.LimitReached, AgentTurnOutcome.DistressReply, AgentTurnOutcome.Failed);
        recent.SelectMany(m => m.FetchedDocs).Should().Contain(d => AgentToolNames.IsHandoffMarker(d));
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var made = _world.Created.Count;

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().HaveCount(made);
        (await AllAsync()).Should().HaveCount(made);
    }

    private Task<IReadOnlyList<AgentConversation>> AllAsync() => _repository.ListAllConversationsWithMessagesAsync(
        unansweredOnly: false, handoffsOnly: false, userId: null, take: 100, skip: 0, CancellationToken.None);
}
