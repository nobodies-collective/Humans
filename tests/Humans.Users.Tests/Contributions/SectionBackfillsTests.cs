using Humans.Users.Services;
using AwesomeAssertions;
using Humans.Base.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;

namespace Humans.Users.Tests.Contributions;

/// <summary>
/// Each status must list exactly what its apply will fix (or <c>done</c> never arrives), and each
/// apply must carry the acting admin and be a no-op once nothing is pending.
/// </summary>
public class SectionBackfillsTests
{
    private readonly IEmailProblemsService _emailProblems = Substitute.For<IEmailProblemsService>();
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly IServiceProvider _services;

    public SectionBackfillsTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_emailProblems);
        _services = services.BuildServiceProvider();
    }

    private static Backfill Migration(string key) =>
        ((ISectionBackfills)new Section()).Backfills().Single(m => string.Equals(m.Key, key, StringComparison.Ordinal));

    [HumansFact]
    public void Migrations_Registered_HaveUniqueUsersKeys()
    {
        var migrations = ((ISectionBackfills)new Section()).Backfills().ToList();

        migrations.Select(m => m.Key).Should().BeEquivalentTo(
        [
            Section.LegacyIdentityEmailsKey,
            Section.ProfilePicturesByUserIdKey,
        ]);
        migrations.Should().OnlyContain(m => string.Equals(m.Section, "Users", StringComparison.Ordinal) && m.Key.StartsWith("users.", StringComparison.Ordinal));
        migrations.Should().OnlyContain(m => !string.IsNullOrWhiteSpace(m.Title) && !string.IsNullOrWhiteSpace(m.Retires));
    }

    [HumansFact]
    public async Task LegacyEmails_Apply_PassesActor()
    {
        var legacyUser = Guid.NewGuid();
        _emailProblems.ScanAsync(Arg.Any<CancellationToken>()).Returns(new EmailProblemsReport(
            Instant.FromUtc(2026, 1, 1, 0, 0),
            [
                new EmailProblem(EmailProblemKind.LegacyIdentityEmailNotInUserEmails, legacyUser, null, null, "old@x.com"),
                new EmailProblem(EmailProblemKind.MultipleIsPrimary, Guid.NewGuid(), null, null, null),
            ]));
        _emailProblems.BackfillLegacyIdentityEmailsAsync(_actorId, Arg.Any<CancellationToken>())
            .Returns([(legacyUser, "old@x.com")]);
        var migration = Migration(Section.LegacyIdentityEmailsKey);

        var status = await migration.Status(_services, CancellationToken.None);
        status.PendingRows.Should().ContainSingle()
            .Which.Should().Equal(legacyUser.ToString(), "old@x.com");

        (await migration.Apply(_services, _actorId, CancellationToken.None)).Should().Be(1);
        await _emailProblems.Received(1).BackfillLegacyIdentityEmailsAsync(_actorId, Arg.Any<CancellationToken>());
    }
}
