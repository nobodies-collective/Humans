using Humans.LLMs.Contracts;

namespace Humans.Agent.Services;

internal interface IAgentToolDispatcher
{
    /// <summary>Success guarantees object arguments with the tool's string fields checked.</summary>
    Task<LLMToolResult> DispatchAsync(
        LLMToolCall call,
        Guid userId,
        CancellationToken cancellationToken);
}
