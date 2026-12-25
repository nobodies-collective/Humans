using Humans.Agent.Data;
using Humans.Agent.Domain;
using Humans.Base.Attributes;
using Humans.Base.Interfaces;

namespace Humans.Agent.Services.Demo;

/// <summary>Stores the demo story's conversations as they are, since asking the assistant would call the provider.</summary>
[InternalContract]
internal interface IAgentDemoWrites : IApplicationService
{
    Task<bool> HasConversationAsync(Guid id, CancellationToken ct = default);

    /// <summary>The conversation and its messages in one save, with the times they carry.</summary>
    Task AddConversationAsync(AgentConversation conversation, CancellationToken ct = default);
}

internal sealed class AgentDemoWrites(IAgentRepository repository) : IAgentDemoWrites
{
    public async Task<bool> HasConversationAsync(Guid id, CancellationToken ct = default) =>
        await repository.GetConversationByIdAsync(id, ct) is not null;

    public Task AddConversationAsync(AgentConversation conversation, CancellationToken ct = default) =>
        repository.AddConversationAsync(conversation, ct);
}
