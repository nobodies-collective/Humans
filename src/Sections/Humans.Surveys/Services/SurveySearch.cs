using System.Globalization;
using Humans.Base.Authorization;
using Humans.Surveys.Contracts;

namespace Humans.Surveys.Services;

/// <summary>
/// The surveys the caller finds on <c>/Search</c>: those waiting for their answer, those they or their work groups made,
/// and closed ones that share their results. An admin finds no more than that. Read once per request, so a result row
/// costs no query.
/// </summary>
internal sealed class SurveySearch(ISurveyService surveys, ICurrentUserContext caller)
{
    private Dictionary<Guid, SurveySearchRow>? _rows;

    public async Task<IReadOnlyDictionary<Guid, SurveySearchRow>> GetRowsAsync(CancellationToken ct = default) =>
        _rows ??= await LoadAsync(ct);

    private async Task<Dictionary<Guid, SurveySearchRow>> LoadAsync(CancellationToken ct)
    {
        if (caller.UserId is not { } userId) return [];

        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var rows = (await surveys.GetUnansweredAsync(userId, culture, ct))
            .ToDictionary(s => s.SurveyId, s => new SurveySearchRow(s.Title, s.Link.Path, Status: null));

        foreach (var survey in await surveys.GetAdminSummariesAsync(ct))
        {
            if (survey.CanView || survey is { ShareResults: true, Status: SurveyStatus.Closed })
                rows.TryAdd(survey.Id, new(survey.Title, $"/Survey/Admin/{PageFor(survey)}/{survey.Id}", survey.Status));
        }

        return rows;
    }

    private static string PageFor(SurveyAdminSummary survey) => survey switch
    {
        { Status: SurveyStatus.Closed } => "Results",
        { Status: SurveyStatus.Draft, CanRun: true } => "Edit",
        _ => "Preview",
    };
}

/// <summary>
/// One survey the caller finds. <c>Path</c> opens it for them; <c>Status</c> is null when it waits for their answer.
/// </summary>
internal sealed record SurveySearchRow(string Title, string Path, SurveyStatus? Status);
