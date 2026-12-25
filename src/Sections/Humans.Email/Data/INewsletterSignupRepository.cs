using Humans.Base.Interfaces.Repositories;
using Humans.Email.Domain;
using NodaTime;

namespace Humans.Email.Data;

internal interface INewsletterSignupRepository : IRepository
{
    Task AddAsync(NewsletterSignup signup, CancellationToken ct = default);

    Task<NewsletterSignup?> GetAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<NewsletterSignup>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    Task MarkConfirmedAsync(Guid id, Instant at, string ipAddress, string userAgent, CancellationToken ct = default);

    Task ReassignAsync(Guid sourceUserId, Guid targetUserId, CancellationToken ct = default);

    Task DeleteAllForUserAsync(Guid userId, CancellationToken ct = default);
}
