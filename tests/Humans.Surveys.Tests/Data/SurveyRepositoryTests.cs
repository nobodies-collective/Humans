using AwesomeAssertions;
using Humans.Surveys.Contracts;
using Humans.Surveys.Data;
using Humans.Surveys.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace Humans.Surveys.Tests.Data;

public sealed class SurveyRepositoryTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 9, 21, 6, 0);
    private readonly SurveysDbContext _db;
    private readonly SurveyRepository _repository;

    public SurveyRepositoryTests()
    {
        var options = TestDbOptions.InMemory<SurveysDbContext>();
        _db = new SurveysDbContext(options);
        _repository = new SurveyRepository(new TestDbContextFactory<SurveysDbContext>(options));
    }

    public void Dispose() => _db.Dispose();

    [HumansFact]
    public async Task GetIdentifiedResponsesForUser_DraftAnswers_IncludesOwnOnly()
    {
        var userId = Guid.NewGuid();
        var survey = Survey(SurveyStatus.Open);
        var draft = new SurveyResponse
        {
            Id = Guid.NewGuid(),
            SurveyId = survey.Id,
            UserId = userId,
            Anonymity = ResponseAnonymity.Identified,
            Answers = [new SurveyAnswer { Id = Guid.NewGuid(), QuestionId = Guid.NewGuid(), TextValue = "saved draft" }],
        };
        await _db.Surveys.AddAsync(survey);
        await _db.SurveyResponses.AddRangeAsync(draft,
            new SurveyResponse { Id = Guid.NewGuid(), SurveyId = survey.Id, UserId = Guid.NewGuid(), Anonymity = ResponseAnonymity.Identified },
            new SurveyResponse { Id = Guid.NewGuid(), SurveyId = survey.Id, Anonymity = ResponseAnonymity.Anonymous, SubmittedAt = Now },
            new SurveyResponse { Id = Guid.NewGuid(), SurveyId = survey.Id, Anonymity = ResponseAnonymity.CompletionTracked, SubmittedAt = Now });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var responses = await _repository.GetIdentifiedResponsesForUserAsync(userId);

        var found = responses.Should().ContainSingle().Which;
        found.Id.Should().Be(draft.Id);
        found.SubmittedAt.Should().BeNull();
        found.Answers.Should().ContainSingle().Which.TextValue.Should().Be("saved draft");
    }

    [HumansFact]
    public async Task GetInvitationsDueForReminderAsync_MixedInvitees_ReturnsDueOnly()
    {
        var openSurvey = Survey(SurveyStatus.Open);
        var draftSurvey = Survey(SurveyStatus.Draft);
        await _db.Surveys.AddRangeAsync([openSurvey, draftSurvey]);
        var due = Invitation(openSurvey.Id, sentAt: Now - Duration.FromDays(7));
        var unsent = Invitation(openSurvey.Id, sentAt: null);
        var alreadyReminded = Invitation(openSurvey.Id, sentAt: Now - Duration.FromDays(7), reminderSentAt: Now);
        var completed = Invitation(openSurvey.Id, sentAt: Now - Duration.FromDays(7), completed: true);
        var tooRecent = Invitation(openSurvey.Id, sentAt: Now - Duration.FromDays(6));
        var closed = Invitation(draftSurvey.Id, sentAt: Now - Duration.FromDays(7));
        await _db.SurveyInvitations.AddRangeAsync(
            [due, unsent, alreadyReminded, completed, tooRecent, closed]);
        await _db.SaveChangesAsync();

        var invitations = await _repository.GetInvitationsDueForReminderAsync(
            Now - Duration.FromDays(7));

        invitations.Should().ContainSingle().Which.Id.Should().Be(due.Id);
    }

    [HumansFact]
    public async Task GetCompletedInvitationCounts_UnsentParticipation_IsLeftOut()
    {
        var survey = Survey(SurveyStatus.Open);
        await _db.Surveys.AddAsync(survey);
        await _db.SurveyInvitations.AddRangeAsync(
            Invitation(survey.Id, sentAt: Now, completed: true),
            Invitation(survey.Id, sentAt: Now),
            Invitation(survey.Id, sentAt: null, completed: true));
        await _db.SaveChangesAsync();

        (await _repository.GetCompletedInvitationCountsAsync())[survey.Id].Should().Be(1);
        (await _repository.GetInvitedCountsBySurveyAsync())[survey.Id].Should().Be(2);
    }

    [HumansFact]
    public async Task SetReminderSentAsync_Stamped_KeepsDeliveryState()
    {
        var survey = Survey(SurveyStatus.Open);
        var invitation = Invitation(survey.Id, sentAt: Now - Duration.FromDays(7));
        invitation.LatestEmailStatus = Base.Enums.EmailOutboxStatus.Queued;
        await _db.Surveys.AddAsync(survey);
        await _db.SurveyInvitations.AddAsync(invitation);
        await _db.SaveChangesAsync();

        await _repository.SetReminderSentAsync(invitation.Id, Now);

        _db.ChangeTracker.Clear();
        var persisted = await _db.SurveyInvitations.SingleAsync(item => item.Id == invitation.Id);
        persisted.ReminderSentAt.Should().Be(Now);
        persisted.SentAt.Should().Be(Now - Duration.FromDays(7));
        persisted.LatestEmailStatus.Should().Be(Base.Enums.EmailOutboxStatus.Queued);
    }

    private static Survey Survey(SurveyStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Status = status,
        CreatedByUserId = Guid.NewGuid(),
        CreatedAt = Now,
        UpdatedAt = Now,
    };

    private static SurveyInvitation Invitation(
        Guid surveyId, Instant? sentAt, Instant? reminderSentAt = null, bool completed = false) => new()
        {
            Id = Guid.NewGuid(),
            SurveyId = surveyId,
            UserId = Guid.NewGuid(),
            SentAt = sentAt,
            ReminderSentAt = reminderSentAt,
            Completed = completed,
            CreatedAt = Now,
        };
}
