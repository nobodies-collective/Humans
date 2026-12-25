using AwesomeAssertions;
using Humans.Base.Demo;
using Humans.Cantina.Contracts;
using Humans.Cantina.Data;
using Humans.Cantina.Domain;
using Humans.Cantina.Services;
using Humans.Cantina.Services.Demo;
using Humans.Users.Contracts;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Cantina.Tests.Services;

public sealed class CantinaDemoStoryTests
{
    private readonly FakeDemoWorld _world = new();
    private readonly DietaryProfileService _dietary;
    private readonly CantinaDemoStory _story;

    public CantinaDemoStoryTests()
    {
        var users = Substitute.For<IUserService>();
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => UserFixtures.MakeUserInfo(call.Arg<Guid>()));
        users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyDictionary<Guid, UserInfo>>(new Dictionary<Guid, UserInfo>()));
        _dietary = new DietaryProfileService(
            new DietaryProfileRepository(new TestDbContextFactory<CantinaDbContext>(TestDbOptions.InMemory<CantinaDbContext>())),
            users, new FakeClock(Instant.FromUtc(2027, 1, 10, 12, 0)));
        _story = new CantinaDemoStory(_dietary);
    }

    [HumansFact]
    public async Task Tell_Crowd_GivesEveryKindOfAnswer()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var answers = await AnswersAsync();
        answers.Select(a => a.DietaryPreference).OfType<string>().Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(DietaryOptions.DietaryPreferences);
        answers.SelectMany(a => a.Allergies).Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(DietaryOptions.AllergyOptions);
        answers.SelectMany(a => a.Intolerances).Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(DietaryOptions.IntoleranceOptions);
        answers.Should().Contain(a => a.DeclinedToAnswer).And.Contain(a => !a.HasPreference && a.Allergies.Count > 0);
        answers.Should().HaveCountLessThan(Volunteers().Count);
    }

    [HumansFact]
    public async Task Tell_Again_KeepsChangedAnswer()
    {
        var changed = _world.Human(1);
        var before = new DietaryProfileInfo(changed, "Carnivore", [], null, [], null);
        (await _dietary.SaveAsync(changed, before)).Should().BeNull();
        await _story.TellAsync(_world, CancellationToken.None);
        var made = _world.Created.Count;

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().HaveCount(made);
        (await _dietary.GetDietaryProfileAsync(changed))!.DietaryPreference.Should().Be("Carnivore");
    }

    private List<Guid> Volunteers() =>
        [.. Enumerable.Range(1, DemoCast.Size).Where(DemoCast.IsActiveVolunteer).Select(_world.Human)];

    private async Task<List<DietaryProfileInfo>> AnswersAsync() =>
        [.. (await _dietary.GetDietaryProfilesAsync(Volunteers())).Values];
}
