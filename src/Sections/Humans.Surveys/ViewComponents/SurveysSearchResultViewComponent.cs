using Humans.Surveys.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Surveys.ViewComponents;

internal sealed class SurveysSearchResultViewComponent(SurveySearch search) : ViewComponent
{
    /// <summary>Renders nothing for a survey the caller does not find.</summary>
    public async Task<IViewComponentResult> InvokeAsync(Guid key) =>
        (await search.GetRowsAsync()).TryGetValue(key, out var row) ? View(row) : Content(string.Empty);
}
