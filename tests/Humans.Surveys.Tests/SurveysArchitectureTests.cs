using AwesomeAssertions;
using Humans.Surveys.Domain;
using Humans.Surveys.Services;
using Microsoft.Extensions.Localization;

namespace Humans.Surveys.Tests;

public class SurveysArchitectureTests
{
    /// <summary>
    /// A CompletionTracked invitation stays linked to its invitee while the response it
    /// produced is anonymous. Any timestamp on the invitation correlates with that response's
    /// <c>SubmittedAt</c> and re-identifies the respondent, so completion is a bare bool.
    /// </summary>
    [HumansFact]
    public void SurveyInvitation_RecordsCompletionAsBoolWithNoTimestamp()
    {
        typeof(SurveyInvitation).GetProperty("CompletedAt").Should().BeNull(
            because: "a precise completion time would correlate with an anon/completion-tracked response's " +
                     "SubmittedAt and re-identify the invitee");
        typeof(SurveyInvitation).GetProperty("UpdatedAt").Should().BeNull(
            because: "no UpdatedAt on invitations — it would leak completion timing");

        typeof(SurveyInvitation).GetProperty("Completed")!.PropertyType
            .Should().Be(typeof(bool));
    }

    [HumansFact]
    public void AuditDiscriminators_Declared_AreLiterals()
    {
        // These are literal string values we store in the DB. Pinned so a rename can't
        // quietly change them and orphan existing audit_log rows
        // (memory/code/type-name-as-persisted-string.md).
        SurveysAuditSubjectTypes.Survey.Should().Be("Survey");
        SurveysAuditSubjectTypes.ReminderJob.Should().Be("SurveyService");
    }

    [HumansFact]
    public void SectionTypes_Localize_UseOwnResourceSet()
    {
        // This section keeps its own translation file. A type that asks for the shared
        // one gets nothing back and shows people the key name instead of the text.
        // SurveyController shipped exactly that bug: it only showed up when a form
        // failed validation, which no page test goes through.
        var localizers = typeof(Section).Assembly.GetTypes()
            .SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters()
                .Where(p => p.ParameterType.IsGenericType
                         && p.ParameterType.GetGenericTypeDefinition() == typeof(IStringLocalizer<>))
                .Select(p => (Type: t, Marker: p.ParameterType.GetGenericArguments()[0]))))
            .ToList();
        localizers.Should().NotBeEmpty("the section's types take localizers; finding none means they are injected some other way now");

        var offenders = localizers
            .Where(x => x.Marker != typeof(SurveysResource))
            .Select(x => $"{x.Type.FullName} takes IStringLocalizer<{x.Marker.Name}>")
            .Order(StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty(
            because: "every Surveys_* key lives in SurveysResource; resolving one through another "
                   + "set renders the key itself and no error");
    }
}
