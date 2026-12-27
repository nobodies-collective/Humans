using Humans.Base.Interfaces.Repositories;
using Humans.Consent.Domain;

namespace Humans.Consent.Data;

internal interface IHoldNameRepository : IRepository
{
    Task<IReadOnlyList<HoldName>> GetAllAsync(CancellationToken ct = default);

    Task AddAsync(HoldName entry, CancellationToken ct = default);

    /// <summary>False when the entry is already gone.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
