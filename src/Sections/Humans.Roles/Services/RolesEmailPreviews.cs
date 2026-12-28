using Humans.Email.Contracts;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>Built through the real send path's builder, so the gallery cannot drift from what members receive.</summary>
internal sealed class RolesEmailPreviews(RolesEmails emails) : IEmailPreviewContributor
{
    private const string SampleRole = "Contact point";
    private const string SampleTeam = "Power";
    private const string SampleLeaving = "Sparkle";

    public IReadOnlyList<EmailPreviewSample> Samples(EmailPreviewPersona persona)
    {
        var to = new EmailTo(Guid.Empty, persona.Email, persona.Name, persona.Culture);
        return
        [
            new("role-stepping-down", "Role: someone steps down",
                emails.SteppingDown(to, SampleLeaving, SampleRole, SampleTeam, new LocalDate(2027, 1, 15), "/Roles")),
            new("role-handover-note-reminder", "Role: handover note reminder", emails.NoteReminder(to, SampleRole, SampleTeam, Guid.Empty)),
            new("role-handover-talk-to-next", "Role: talk to the next person", emails.TalkToNext(to, SampleRole, SampleTeam, Guid.Empty)),
            new("role-handover-talk-to-previous", "Role: talk to the previous person",
                emails.TalkToPrevious(to, SampleLeaving, SampleRole, SampleTeam, Guid.Empty)),
        ];
    }
}
