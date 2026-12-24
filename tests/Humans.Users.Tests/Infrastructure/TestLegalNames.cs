using Humans.Audit.Contracts;
using Humans.Consent.Contracts;
using Humans.Email.Contracts;
using Humans.Notifications.Contracts;
using Humans.Users.Data.Repositories;
using Humans.Users.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;

namespace Humans.Users.Tests.Infrastructure;

internal static class TestLegalNames
{
    /// <summary>Nobody is cleared, so no name is locked, unless <paramref name="consent"/> says otherwise.</summary>
    public static LegalNameService Create(
        IUserRepository repo, IUserManagement users, IConsentService? consent = null, UsersCaller? caller = null,
        IEmailService? email = null, INotificationEmitter? notifier = null, IAuditLogService? audit = null) =>
        new(repo, users, consent ?? Consent(cleared: false), caller ?? TestUsersCaller.Create(new FakeCurrentUserContext()),
            email ?? Substitute.For<IEmailService>(), TestUsersEmails.Create(),
            notifier ?? Substitute.For<INotificationEmitter>(), audit ?? Substitute.For<IAuditLogService>(),
            SystemClock.Instance, NullLogger<LegalNameService>.Instance);

    public static IConsentService Consent(bool cleared)
    {
        var consent = Substitute.For<IConsentService>();
        consent.GetConsentReviewAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ConsentReviewInfo.None() with { IsApproved = cleared });
        return consent;
    }
}
