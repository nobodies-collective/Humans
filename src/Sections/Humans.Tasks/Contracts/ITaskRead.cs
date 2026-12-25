using Humans.Base.Interfaces;

namespace Humans.Tasks.Contracts;

/// <summary>What another section may ask about tasks.</summary>
public interface ITaskRead : IApplicationService
{
    /// <summary>
    /// Everyone confirmed on a task of the active event or on one with no event. Finished tasks count, cancelled ones and
    /// waiting requests don't. Only from tasks the caller may see.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetPeopleOnTasksAsync(CancellationToken ct = default);
}
