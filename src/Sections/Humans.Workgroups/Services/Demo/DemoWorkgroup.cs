using Humans.Users.Contracts;
using Humans.Workgroups.Domain;
using NodaTime;

namespace Humans.Workgroups.Services.Demo;

/// <summary>
/// Puts one demo group together. People are cast numbers and every date is a number of days before today, negative for
/// the future. The Board's part is done by the admin who started the run.
/// </summary>
internal sealed class DemoWorkgroup(
    Guid id, Instant now, DateTimeZone zone, IReadOnlyDictionary<int, UserInfo> crowd, Guid boardUserId)
{
    public Workgroup Entity { get; } = new() { Id = id, CreatedAt = now, UpdatedAt = now };

    public Guid BoardUserId => boardUserId;

    private LocalDate Today => now.InZone(zone).Date;

    public LocalDate Day(int daysAgo) => Today.PlusDays(-daysAgo);

    public Instant At(int daysAgo) => now - Duration.FromDays(daysAgo);

    /// <summary>The last <paramref name="weekday"/> before today.</summary>
    public int DaysSince(IsoDayOfWeek weekday) => Period.DaysBetween(Today.With(DateAdjusters.Previous(weekday)), Today);

    public Guid Human(int n) => crowd[n].Id;

    public string Name(int n) => crowd[n].BurnerName;

    /// <summary>What an application fills in; the applicant is the first coordinator.</summary>
    public void Apply(
        string name, string purpose, string deliverable, WorkgroupDeliverableKind kind, WorkgroupAudience audience,
        int? targetDaysAgo, int appliedDaysAgo, int applicant)
    {
        Entity.Name = name;
        Entity.Purpose = purpose;
        Entity.Deliverable = deliverable;
        Entity.DeliverableKind = kind;
        Entity.Audience = audience;
        Entity.TargetDate = targetDaysAgo is { } target ? Day(target) : null;
        Entity.Status = WorkgroupStatus.Applied;
        Entity.AppliedAt = At(appliedDaysAgo);
        Entity.AppliedByUserId = Human(applicant);
        Member(applicant, appliedDaysAgo, WorkgroupMemberRole.Coordinator);
        Log(WorkgroupLogKind.Applied, appliedDaysAgo);
    }

    public void Register(int daysAgo)
    {
        Entity.Status = WorkgroupStatus.Active;
        Entity.RegisteredAt = At(daysAgo);
        Log(WorkgroupLogKind.Registered, daysAgo);
    }

    public void End(WorkgroupStatus status, WorkgroupLogKind kind, int daysAgo, string? reasons, WorkgroupDormantReason? dormant = null,
        int? by = null)
    {
        Entity.Status = status;
        Entity.DormantReason = dormant;
        Entity.Reasons = reasons;
        // A refused application never started, so it has no end either.
        Entity.EndedAt = status == WorkgroupStatus.Refused ? null : At(daysAgo);
        Log(kind, daysAgo, reasons ?? dormant?.ToString(), by);
    }

    public void Budget(decimal amount, int accountNumber, int daysAgo)
    {
        Entity.BudgetAmount = amount;
        Entity.HoldedAccountNumber = accountNumber;
        // Holded's own ids are 24 hex characters, so this can never name a real account.
        Entity.HoldedAccountId = $"demo-account-{accountNumber}";
        Log(WorkgroupLogKind.BudgetSet, daysAgo, WorkgroupService.BudgetLogBody(Entity)).AuthorUserId = boardUserId;
    }

    public void Member(
        int human, int joinedDaysAgo, WorkgroupMemberRole role = WorkgroupMemberRole.Member, int? leftDaysAgo = null,
        bool isPending = false) =>
        Entity.Members.Add(new WorkgroupMember
        {
            Id = Guid.NewGuid(),
            WorkgroupId = id,
            UserId = Human(human),
            Role = role,
            JoinedAt = At(joinedDaysAgo),
            LeftAt = leftDaysAgo is { } left ? At(left) : null,
            IsPending = isPending ? true : null,
        });

    public WorkgroupLogEntry Log(
        WorkgroupLogKind kind, int daysAgo, string? body = null, int? author = null, string? title = null,
        Guid? meetingId = null, Guid? documentId = null)
    {
        var entry = new WorkgroupLogEntry
        {
            Id = Guid.NewGuid(),
            WorkgroupId = id,
            Kind = kind,
            OccurredOn = Day(daysAgo),
            Title = title,
            Body = body,
            AuthorUserId = author is { } n ? Human(n) : null,
            MeetingId = meetingId,
            DocumentId = documentId,
            CreatedAt = At(daysAgo),
            UpdatedAt = At(daysAgo),
        };
        Entity.LogEntries.Add(entry);
        return entry;
    }

    /// <summary>An hour and a half from 19:00, once or every week.</summary>
    public WorkgroupMeeting Meeting(
        string title, LocalDate first, int author, string? location, string? locationUrl = null, bool isPublic = false,
        bool weekly = false, string? description = null)
    {
        var start = first.At(new LocalTime(19, 0)).InZoneLeniently(zone).ToInstant();
        var meeting = new WorkgroupMeeting
        {
            Id = Guid.NewGuid(),
            WorkgroupId = id,
            Title = title,
            StartUtc = start,
            EndUtc = start + Duration.FromMinutes(90),
            RecurrenceRule = weekly ? "FREQ=WEEKLY" : null,
            RecurrenceTimezone = weekly ? zone.Id : null,
            Description = description,
            Location = location,
            LocationUrl = locationUrl,
            IsPublic = isPublic,
            CreatedByUserId = Human(author),
            CreatedAt = start - Duration.FromDays(7),
            UpdatedAt = start - Duration.FromDays(7),
        };
        Entity.Meetings.Add(meeting);
        return meeting;
    }

    public WorkgroupDocument Draft(
        string title, int daysAgo, int author, string body, WorkgroupDocumentKind kind = WorkgroupDocumentKind.Deliverable)
    {
        var document = new WorkgroupDocument
        {
            Id = Guid.NewGuid(),
            WorkgroupId = id,
            Title = title,
            Kind = kind,
            Body = body,
            Status = WorkgroupDocumentStatus.Draft,
            CreatedByUserId = Human(author),
            UpdatedByUserId = Human(author),
            CreatedAt = At(daysAgo),
            UpdatedAt = At(daysAgo),
        };
        Entity.Documents.Add(document);
        return document;
    }

    public void Publish(WorkgroupDocument document, int daysAgo)
    {
        document.Status = WorkgroupDocumentStatus.Published;
        LogDocument(WorkgroupLogKind.DocumentPublished, document, daysAgo);
    }

    public void OpenComments(WorkgroupDocument document, int fromDaysAgo, int toDaysAgo, params string[] categories)
    {
        document.CommentCategories = [.. categories];
        document.CommentsOpenAt = At(fromDaysAgo);
        document.CommentsCloseAt = At(toDaysAgo);
        LogDocument(WorkgroupLogKind.CommentPeriodOpened, document, fromDaysAgo);
        if (toDaysAgo >= 0) LogDocument(WorkgroupLogKind.CommentPeriodClosed, document, toDaysAgo);
    }

    public void Deliver(WorkgroupDocument document, int daysAgo)
    {
        document.Status = WorkgroupDocumentStatus.Delivered;
        document.DeliveredAt = At(daysAgo);
        LogDocument(WorkgroupLogKind.Delivered, document, daysAgo);
    }

    public void BoardAnswer(WorkgroupDocument document, int daysAgo, WorkgroupDisposition disposition, string note)
    {
        document.Disposition = disposition;
        document.DispositionNote = note;
        document.DispositionAt = At(daysAgo);
        document.DispositionByUserId = boardUserId;
        Log(WorkgroupLogKind.DispositionRecorded, daysAgo, $"{disposition}: {note}", documentId: document.Id);
    }

    public WorkgroupDocumentComment Comment(
        WorkgroupDocument document, string category, int author, int daysAgo, string body,
        WorkgroupCommentDisposition disposition = WorkgroupCommentDisposition.Pending, string? response = null, int? responder = null)
    {
        var comment = new WorkgroupDocumentComment
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            Category = category,
            AuthorUserId = Human(author),
            Body = body,
            CreatedAt = At(daysAgo),
            Disposition = disposition,
            Response = response,
            RespondedByUserId = responder is { } n ? Human(n) : null,
            RespondedAt = responder is null ? null : At(daysAgo - 1),
        };
        document.Comments.Add(comment);
        return comment;
    }

    private void LogDocument(WorkgroupLogKind kind, WorkgroupDocument document, int daysAgo) =>
        Log(kind, daysAgo, document.Title, documentId: document.Id).AuthorUserId = document.CreatedByUserId;
}
