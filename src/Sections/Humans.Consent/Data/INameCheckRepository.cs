using Humans.Base.Interfaces.Repositories;
using Humans.Consent.Domain;

namespace Humans.Consent.Data;

internal interface INameCheckRepository : IRepository
{
    Task<IReadOnlyList<NameCheck>> GetAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<NameCheck>> GetByUserIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);

    /// <summary>Replaces the earlier answer about the same people.</summary>
    Task SaveAsync(IReadOnlyCollection<NameCheck> checks, CancellationToken ct = default);

    Task DeleteAsync(Guid userId, CancellationToken ct = default);
}
