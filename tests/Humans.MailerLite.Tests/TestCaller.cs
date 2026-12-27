using Humans.Auth.Contracts;
using Humans.MailerLite.Services;
using NSubstitute;

namespace Humans.MailerLite.Tests;

/// <summary>MailerLite callers for service tests: a signed-in Admin, or the scheduled job.</summary>
internal static class TestCaller
{
    public static readonly Guid AdminId = Guid.NewGuid();

    public static MailerLiteCaller Admin()
    {
        var roles = Substitute.For<ISystemRoleService>();
        roles.IsUserAdminAsync(AdminId, Arg.Any<CancellationToken>()).Returns(true);
        return new MailerLiteCaller(new FakeCurrentUserContext().AsUser(AdminId), roles);
    }

    public static MailerLiteCaller System() => new(
        new FakeCurrentUserContext().AsSystem("MailerLiteAudienceSyncJob"),
        Substitute.For<ISystemRoleService>());

    public static MailerLiteCaller Member() => new(
        new FakeCurrentUserContext().AsUser(Guid.NewGuid()),
        Substitute.For<ISystemRoleService>());
}
