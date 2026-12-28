using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Consent.Data;
using Humans.Consent.Domain;
using Humans.Consent.Services;
using Humans.LLMs.Contracts;
using Humans.Users.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Consent.Tests.Services;

public sealed class NameCheckServiceTests
{
    private readonly INameCheckRepository _repo = Substitute.For<INameCheckRepository>();
    private readonly IHoldNameRepository _holdNames = Substitute.For<IHoldNameRepository>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICronRunNow _cron = Substitute.For<ICronRunNow>();
    private readonly ScriptedModel _model = new();
    private readonly List<NameCheck> _saved = [];

    public NameCheckServiceTests()
    {
        _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns([]);
        _ = _repo.SaveAsync(Arg.Do<IReadOnlyCollection<NameCheck>>(_saved.AddRange), Arg.Any<CancellationToken>());
        _holdNames.GetAllAsync(Arg.Any<CancellationToken>()).Returns([new HoldName { Name = "Zelda Quux", Note = "a private note" }]);
    }

    private NameCheckService BuildSut(bool isAdmin = false)
    {
        var clock = new FakeClock(Instant.FromUnixTimeSeconds(1));
        return new(_repo, _users,
            new HoldListService(_holdNames, TestConsentCaller.Create(new FakeCurrentUserContext(), () => false), _audit, _users, clock),
            _model, _audit, TestConsentCaller.Create(new FakeCurrentUserContext().AsUser(Guid.NewGuid()), () => isAdmin), _cron, clock, NullLogger<NameCheckService>.Instance);
    }

    [HumansFact]
    public async Task RunAsync_NewNames_SendsThemToHaikuWithNothingElse()
    {
        var person = Person("Ana\nMaría", "Blorp");
        StubPeople(person, Person("Zelda", "Quux"), Person("Daffy", "Duck"),
            Person("Fake", "Persona") with { IsFake = true }, Person("Out", "Rejected") with { State = UserState.Rejected });
        _model.Answers.Enqueue(Answered("""{"marked":[]}"""));

        await BuildSut().RunAsync();

        var request = _model.Requests.Should().ContainSingle().Subject;
        request.Model.Should().Be("claude-haiku-5-5");
        request.Messages.Should().ContainSingle().Which.Text.Should().Be("1 | Ana María | Blorp\n");
        _saved.Should().ContainSingle().Which.Should().BeEquivalentTo(new { UserId = person.Id, Name = person.FullName, Reason = (string?)null });
    }

    [HumansFact]
    public async Task RunAsync_MarkedName_KeepsTheReasonForThatPerson()
    {
        var toaster = Person("Purple", "Toaster");
        StubPeople(Person("Ana", "Blorp"), toaster);
        _model.Answers.Enqueue(Answered("""{"marked":[{"number":2,"reason":"Reads like an object"}]}"""));

        await BuildSut().RunAsync();

        _saved.Should().HaveCount(2);
        _saved.Should().ContainSingle(c => c.Reason != null).Which.Should().BeEquivalentTo(
            new { UserId = toaster.Id, Reason = "Reads like an object" });
        await _audit.Received(1).LogAsync(ConsentAuditActions.NamesChecked, Arg.Any<string>(), Guid.Empty,
            Arg.Is<string>(d => d.Contains("2 legal names; 1 marked") && !d.Contains("Toaster")), nameof(NameCheckService));
    }

    [HumansFact]
    public async Task RunAsync_NameAlreadyChecked_IsAskedOnlyAfterItChanges()
    {
        var same = Person("Ana", "Blorp");
        var renamed = Person("Bo", "Newname");
        StubPeople(same, renamed);
        _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
            [new NameCheck { UserId = same.Id, Name = "Ana Blorp" }, new NameCheck { UserId = renamed.Id, Name = "Bo Oldname" }]);
        _model.Answers.Enqueue(Answered("""{"marked":[]}"""));

        await BuildSut().RunAsync();

        _model.Requests.Should().ContainSingle().Which.Messages[0].Text.Should().Be("1 | Bo | Newname\n");
    }

    /// <summary>A number outside the batch means the answer cannot be trusted for any line of it.</summary>
    [HumansTheory]
    [InlineData("""{"marked":[{"number":101,"reason":"x"}]}""", "end_turn")]
    [InlineData("not json", "end_turn")]
    [InlineData("""{"marked":[]}""", "max_tokens")]
    [InlineData("""{"marked":[]}""", "refusal")]
    public async Task RunAsync_UnusableBatch_IsLeftForNextTime(string answer, string stopReason)
    {
        StubPeople([.. Enumerable.Range(0, 101).Select(_ => Person("Ana", "Blorp"))]);
        _model.Answers.Enqueue(Answered(answer, stopReason));
        _model.Answers.Enqueue(Answered("""{"marked":[]}"""));

        await BuildSut().Invoking(s => s.RunAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*100 names*");

        _saved.Should().ContainSingle();
    }

    /// <summary>A run also saves the names it finds nothing wrong with, so marks alone are not a first run.</summary>
    [HumansTheory]
    [InlineData(null, 1)]
    [InlineData("Demo mark", 0)]
    public async Task RunWeeklyAsync_BeforeTheFirstRun_SendsNothing(string? earlierReason, int expectedRequests)
    {
        StubPeople(Person("Ana", "Blorp"));
        _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
            [new NameCheck { UserId = Guid.NewGuid(), Name = "Bo Earlier", Reason = earlierReason }]);
        _model.Answers.Enqueue(Answered("""{"marked":[]}"""));

        await BuildSut().RunWeeklyAsync();

        _model.Requests.Should().HaveCount(expectedRequests);
    }

    [HumansFact]
    public async Task StartFirstRunAsync_Admin_StartsItOnce()
    {
        (await BuildSut(isAdmin: true).StartFirstRunAsync()).Should().BeTrue();
        _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns([new NameCheck { UserId = Guid.NewGuid(), Name = "Bo Earlier" }]);
        (await BuildSut(isAdmin: true).StartFirstRunAsync()).Should().BeFalse();

        _cron.ReceivedWithAnyArgs(1).Run<NameCheckService>(default!, default!);
    }

    [HumansFact]
    public async Task StartFirstRunAsync_NotAdmin_IsRefused()
    {
        await BuildSut().Invoking(s => s.StartFirstRunAsync()).Should().ThrowAsync<AccessDeniedException>();

        _cron.DidNotReceiveWithAnyArgs().Run<NameCheckService>(default!, default!);
    }

    [HumansFact]
    public async Task RunAsync_OutOfCredit_StopsAsking()
    {
        StubPeople([.. Enumerable.Range(0, 101).Select(_ => Person("Ana", "Blorp"))]);
        _model.Answers.Enqueue([new(null, null, new LLMUsage(0, 0, 0, 0, "error"), Failure: new LLMFailure(true, "billing"))]);

        await BuildSut().Invoking(s => s.RunAsync()).Should().ThrowAsync<InvalidOperationException>();

        _model.Requests.Should().ContainSingle();
        _saved.Should().BeEmpty();
    }

    [HumansFact]
    public async Task RunAsync_AccountDeletedMeanwhile_SavesNothingAboutIt()
    {
        var person = Person("Ana", "Blorp");
        _users.GetAllUserInfosAsync(Arg.Any<CancellationToken>()).Returns(
            _ => Task.FromResult<IReadOnlyCollection<UserInfo>>([person]),
            _ => Task.FromResult<IReadOnlyCollection<UserInfo>>([person with { State = UserState.Deleted }]));
        _model.Answers.Enqueue(Answered("""{"marked":[]}"""));

        await BuildSut().RunAsync();

        _saved.Should().BeEmpty();
    }

    [HumansFact]
    public async Task PersonalData_Answer_IsExportedThenErased()
    {
        var userId = Guid.NewGuid();
        _repo.GetByUserIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new NameCheck { UserId = userId, Name = "Purple Toaster", Reason = "Reads like an object" }]);

        var slice = (await BuildSut().ContributeForUserAsync(userId, CancellationToken.None)).Should().ContainSingle().Subject;
        await BuildSut().EraseForUserAsync(userId, CancellationToken.None);

        slice.Data.Should().BeEquivalentTo(new[] { new { Name = "Purple Toaster", Reason = "Reads like an object" } });
        await _repo.Received(1).DeleteAsync(userId, Arg.Any<CancellationToken>());
    }

    private void StubPeople(params UserInfo[] people) =>
        _users.GetAllUserInfosAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyCollection<UserInfo>>(people));

    private static UserInfo Person(string firstName, string lastName)
    {
        var profile = UserFixtures.Profile(createdAt: Instant.FromUnixTimeSeconds(1));
        return UserInfo.Create(
            new User
            {
                Id = Guid.NewGuid(),
                BurnerName = "Burner",
                FirstName = firstName,
                LastName = lastName,
                State = UserFixtures.StateFor(profile, "Burner", firstName, lastName),
            }, [], [], profile: profile);
    }

    private static LLMStreamEvent[] Answered(string json, string stopReason = "end_turn") =>
        [new(json, null, null), new(null, null, new LLMUsage(10, 10, 0, 0, stopReason))];

    private sealed class ScriptedModel : ILLMsService
    {
        public Queue<LLMStreamEvent[]> Answers { get; } = new();
        public List<LLMRequest> Requests { get; } = [];

        public async IAsyncEnumerable<LLMStreamEvent> StreamAsync(
            LLMRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            foreach (var evt in Answers.Dequeue())
            {
                await Task.Yield();
                yield return evt;
            }
        }

        public Task<int> CountTokensAsync(string? model, string text, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public LLMModelPrice GetPrice(string model) => throw new NotSupportedException();
    }
}
