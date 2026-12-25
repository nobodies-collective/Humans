using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Surveys.Contracts;
using Humans.Surveys.Services;
using Humans.Surveys.ViewComponents;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Humans.Surveys.Tests.Services;

public sealed class SurveySearchTests
{
    private readonly Guid _me = Guid.NewGuid();
    private readonly ISurveyService _surveys = Substitute.For<ISurveyService>();

    public SurveySearchTests()
    {
        _surveys.GetUnansweredAsync(_me, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        _surveys.GetAdminSummariesAsync(Arg.Any<CancellationToken>()).Returns([]);
    }

    /// <summary>The service lists every survey for an admin; search leaves out what an ordinary member would not see.</summary>
    [HumansTheory]
    [Xunit.InlineData(false, false, SurveyStatus.Closed, false)]
    [Xunit.InlineData(false, true, SurveyStatus.Open, false)]
    [Xunit.InlineData(false, true, SurveyStatus.Closed, true)]
    [Xunit.InlineData(true, false, SurveyStatus.Draft, true)]
    public async Task Search_ListedSurvey_NeedsOrdinarySight(bool canView, bool shared, SurveyStatus status, bool found)
    {
        _surveys.GetAdminSummariesAsync(Arg.Any<CancellationToken>()).Returns([Listed(status, canView, shared)]);

        (await SearchAsync("welfare")).Any().Should().Be(found);
    }

    [HumansFact]
    public async Task Search_SurveyToAnswer_LeadsToTheAnswerPage()
    {
        var mine = Listed(SurveyStatus.Open, canView: true, shared: false);
        _surveys.GetAdminSummariesAsync(Arg.Any<CancellationToken>()).Returns([mine]);
        _surveys.GetUnansweredAsync(_me, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([new SurveyToAnswer(mine.Id, mine.Title, new SurveyOfficialLink("a b", null))]);

        (await SearchAsync("welfare")).Should().ContainSingle();
        (await Search().GetRowsAsync())[mine.Id].Path.Should().Be("/Survey/Answer?t=a%20b");
    }

    [HumansTheory]
    [Xunit.InlineData(SurveyStatus.Draft, true, "Edit")]
    [Xunit.InlineData(SurveyStatus.Draft, false, "Preview")]
    [Xunit.InlineData(SurveyStatus.Open, true, "Preview")]
    [Xunit.InlineData(SurveyStatus.Closed, true, "Results")]
    public async Task Row_ListedSurvey_OpensPageTheViewerMayUse(SurveyStatus status, bool canRun, string page)
    {
        var survey = Listed(status, canView: true, shared: false) with { CanRun = canRun };
        _surveys.GetAdminSummariesAsync(Arg.Any<CancellationToken>()).Returns([survey]);

        (await Search().GetRowsAsync())[survey.Id].Path.Should().Be($"/Survey/Admin/{page}/{survey.Id}");
    }

    private SurveySearch Search() => new(_surveys, new FakeCurrentUserContext().AsUser(_me));

    private async Task<IReadOnlyList<SearchHit>> SearchAsync(string query)
    {
        var services = new ServiceCollection().AddSingleton(Search()).BuildServiceProvider();
        var category = ((ISearchContributor)new Section()).Categories().Should().ContainSingle().Subject;
        category.ResultComponent.Should().Be<SurveysSearchResultViewComponent>();
        return await category.SearchAsync(services, query, CancellationToken.None);
    }

    private static SurveyAdminSummary Listed(SurveyStatus status, bool canView, bool shared) => new(
        Guid.NewGuid(), "Welfare feedback", status, 0, 0, Guid.NewGuid(), null, false, null,
        CanView: canView, ShareResults: shared);
}
