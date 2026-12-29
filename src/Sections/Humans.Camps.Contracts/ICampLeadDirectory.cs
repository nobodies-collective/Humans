namespace Humans.Camps.Contracts;

public interface ICampLeadDirectory
{
    /// <summary>Everyone who leads a camp.</summary>
    Task<IReadOnlyList<Guid>> GetActiveLeadUserIdsAsync(CancellationToken cancellationToken = default);

    Task<bool> IsLeadAnywhereAsync(Guid userId, CancellationToken cancellationToken = default);
}
