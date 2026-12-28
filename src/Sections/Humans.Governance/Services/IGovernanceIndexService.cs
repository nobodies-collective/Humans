using Humans.Base.Interfaces;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;
using NodaTime;

namespace Humans.Governance.Services;

internal interface IGovernanceIndexService : IApplicationService
{
    /// <summary>The page as the caller sees it.</summary>
    Task<GovernanceIndexData> GetIndexDataAsync(CancellationToken ct = default);

    /// <summary>The body's members, and its group and files: null when it has none, or when the caller is neither one of its
    /// members nor Board or Admin. <c>Manage</c> is what is stored, for Board and Admin to edit; null for anyone else.</summary>
    Task<GovernanceBodyPageData> GetBodyPageAsync(GovernanceBody body, CancellationToken ct = default);
}

internal sealed record GovernanceIndexData(
    Dictionary<string, string> StatutesContent,
    bool HasApplication,
    ApplicationStatus? ApplicationStatus,
    MembershipTier? ApplicationTier,
    Instant? ApplicationSubmittedAt,
    Instant? ApplicationResolvedAt,
    LocalDate? ApplicationTermExpiresAt,
    bool CanApply,
    bool IsApprovedColaborador,
    int ColaboradorCount,
    int AsociadoCount,
    IReadOnlyList<Guid> BoardMemberIds,
    int UnvotedApplicationCount,
    IReadOnlyList<GovernanceBodyAccess> YourAccess,
    MembershipTier CurrentTier,
    Instant? MemberSince);

internal sealed record GovernanceBodyPageData(
    GovernanceBody Body,
    IReadOnlyList<Guid> MemberIds,
    GovernanceBodyAccess? Links,
    GovernanceBodyLinks? Manage);

/// <summary>A body's Google group address and files, as shown to members.</summary>
internal sealed record GovernanceBodyAccess(
    GovernanceBody Body,
    string? GroupAddress,
    IReadOnlyList<GovernanceBodyAccessFile> Files);

internal sealed record GovernanceBodyAccessFile(string Name, string? Url);
