using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Email.Contracts;
using Humans.Grants.Domain;
using Humans.Grants.Services;
using Humans.Grants.Services.Demo;
using Humans.Grants.Tests.Infrastructure;
using Humans.Users.Contracts;
using NSubstitute;

namespace Humans.Grants.Tests.Services;

public sealed class DemoStoryTests : GrantsTestHarness
{
    [HumansTheory]
    [Xunit.InlineData("program")]
    [Xunit.InlineData("revoked")]
    public async Task Tell_InterruptedLedger_PreservesOwnedRows(string interruptedKey)
    {
        var actor = SeedUser();
        Roles.IsUserAdminAsync(actor, Arg.Any<CancellationToken>()).Returns(true);
        Settings.GetActiveEventSettings().Returns(Event2027);
        var crowd = FakeCast();
        var unrelatedProgram = await SeedProgramAsync();
        var unrelatedGrant = await SeedGrantAsync(unrelatedProgram);
        var made = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var interrupted = false;
        var world = World(actor, crowd, made, key =>
        {
            if (interrupted || !key.Contains(interruptedKey, StringComparison.Ordinal)) return false;
            interrupted = true;
            return true;
        });
        var service = NewService();
        var story = new GrantsDemoStory(service, Settings, Users);

        await FluentActions.Awaiting(() => story.TellAsync(world, CancellationToken.None)).Should().ThrowAsync<IOException>();
        await story.TellAsync(world, CancellationToken.None);
        var program = (await service.GetProgramsAsync()).Single(p => p.Id != unrelatedProgram.Id);
        var states = program.Grants.Select(g => g.State(Today));
        states.Should().BeEquivalentTo([GrantState.Active, GrantState.Expired, GrantState.Revoked]);
        program.Grants.Select(g => g.UserId).Should().BeEquivalentTo(crowd.Values);
        var changed = new ProgramSave("Tester renamed this", program.Entitles, "Tester note", program.EventSettingsId,
            program.IssuedBy, program.SourceKey, program.GrantsExpireOn, program.Status, program.ManagerUserIds);
        (await service.UpdateProgramAsync(program.Id, changed, actor, CancellationToken.None)).Refusal.Should().BeNull();
        await story.TellAsync(world, CancellationToken.None);
        var retained = (await service.GetProgramAsync(program.Id))!;
        retained.Name.Should().Be(changed.Name);
        retained.Description.Should().Be(changed.Description);
        retained.Grants.Select(g => g.Id).Should().BeEquivalentTo(program.Grants.Select(g => g.Id));
        made.Should().HaveCount(4);
        await Email.Received(4).SendAsync(Arg.Is<EmailMessage>(m => crowd.Values.Any(id => m.RecipientEmail == $"{id}@example.org")),
            Arg.Any<CancellationToken>());
        Email.ReceivedCalls().Should().HaveCount(4);
        AuditLog.ReceivedCalls().Count(c => c.GetArguments().FirstOrDefault() is AuditActionDefinition action && action == GrantsAuditActions.GrantIssued).Should().Be(3);

        await story.RetireAsync(world, CancellationToken.None);
        await story.RetireAsync(world, CancellationToken.None);

        var retired = (await service.GetProgramAsync(program.Id))!;
        retired.Status.Should().Be(GrantProgramStatus.Closed);
        retired.Grants.Should().HaveCount(3).And.OnlyContain(g => g.RevokedAt != null);
        (await service.GetProgramAsync(unrelatedProgram.Id))!.Status.Should().Be(GrantProgramStatus.Open);
        (await ReadGrantAsync(unrelatedGrant.Id)).RevokedAt.Should().BeNull();
        Email.ReceivedCalls().Should().HaveCount(6);
        await world.DidNotReceive().MarkLeftBehindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [Xunit.InlineData(false)]
    [Xunit.InlineData(true)]
    public async Task Tell_UnsafeRecipient_CreatesNothing(bool merged)
    {
        var actor = SeedUser();
        Roles.IsUserAdminAsync(actor, Arg.Any<CancellationToken>()).Returns(true);
        Settings.GetActiveEventSettings().Returns(Event2027);
        var crowd = FakeCast();
        var id = crowd.Values.First();
        Users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(new ValueTask<UserInfo?>(
            UserFixtures.MakeUserInfo(merged ? Guid.NewGuid() : id) with { IsFake = merged }));
        var world = World(actor, crowd, new(StringComparer.Ordinal), _ => false);

        await new GrantsDemoStory(NewService(), Settings, Users).TellAsync(world, CancellationToken.None);

        (await NewService().GetProgramsAsync()).Should().BeEmpty();
        Email.ReceivedCalls().Should().BeEmpty();
        Notifications.ReceivedCalls().Should().BeEmpty();
        world.Received(1).Report(Arg.Is<string>(line => line.Contains("fake", StringComparison.Ordinal)));
    }

    [HumansFact]
    public async Task Tell_NamedNonAdmin_CannotBorrowAmbientAdmin()
    {
        ActAs(SeedUser());
        var actor = SeedUser();
        Settings.GetActiveEventSettings().Returns(Event2027);
        var world = World(actor, FakeCast(), new(StringComparer.Ordinal), _ => false);

        await FluentActions.Awaiting(() => new GrantsDemoStory(NewService(), Settings, Users).TellAsync(world, CancellationToken.None))
            .Should().ThrowAsync<AccessDeniedException>();

        (await NewService().GetProgramsAsync()).Should().BeEmpty();
        Email.ReceivedCalls().Should().BeEmpty();
    }

    private Dictionary<string, Guid> FakeCast()
    {
        var crowd = new[] { 11, 12, 13 }.ToDictionary(DemoCast.HumanKey, _ => SeedUser(), StringComparer.Ordinal);
        foreach (var id in crowd.Values)
            Users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(new ValueTask<UserInfo?>(
                (UserFixtures.MakeUserInfo(id) with { IsFake = true }).WithEmail($"{id}@example.org")));
        return crowd;
    }

    private static IDemoWorld World(Guid actor, IReadOnlyDictionary<string, Guid> crowd,
        Dictionary<string, Guid> made, Func<string, bool> interrupt)
    {
        var planned = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var world = Substitute.For<IDemoWorld>();
        world.ActorUserId.Returns(actor);
        world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            Task.FromResult<IReadOnlyDictionary<string, Guid>>(string.Equals(call.Arg<string>(), DemoCast.HumanKeyPrefix, StringComparison.Ordinal)
                ? crowd : made.Where(pair => pair.Key.StartsWith(call.Arg<string>(), StringComparison.Ordinal))
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)));
        world.EnsureAsync(Arg.Any<string>(), Arg.Any<Func<Guid, CancellationToken, Task<bool>>>(),
            Arg.Any<Func<Guid, CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var key = call.Arg<string>();
            var ct = call.Arg<CancellationToken>();
            if (made.TryGetValue(key, out var existing)
                && await call.ArgAt<Func<Guid, CancellationToken, Task<bool>>>(1)(existing, ct)) return existing;
            if (!planned.TryGetValue(key, out var id)) planned[key] = id = Guid.NewGuid();
            var created = await call.ArgAt<Func<Guid, CancellationToken, Task<Guid>>>(2)(id, ct);
            if (interrupt(key)) throw new IOException("Ledger update interrupted");
            made[key] = created;
            return created;
        });
        return world;
    }
}
