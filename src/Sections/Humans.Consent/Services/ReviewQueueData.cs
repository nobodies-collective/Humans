using Humans.Consent.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Consent.Services;

internal sealed record ReviewQueueData(
    List<UserInfo> Pending,
    List<UserInfo> Flagged,
    Dictionary<Guid, ConsentProgress> ConsentProgress,
    IReadOnlyDictionary<Guid, NameConcern> NameConcerns);

/// <summary>An active account whose legal name looks suspicious; null status means never reviewed.</summary>
internal sealed record NameCheckRow(
    Guid UserId,
    string LegalName,
    NameConcern Concern,
    ConsentCheckStatus? Status,
    Instant JoinedAt);
