using Humans.Governance.Contracts;
using NodaTime;

namespace Humans.Governance.Services.Dtos;

internal sealed record ApplicationDecisionResult(bool Success, string? ErrorKey = null, Guid? ApplicationId = null);

internal sealed record ApplicationRenewalReminderCandidate(
    Guid Id,
    Guid UserId,
    MembershipTier MembershipTier,
    LocalDate? TermExpiresAt);
