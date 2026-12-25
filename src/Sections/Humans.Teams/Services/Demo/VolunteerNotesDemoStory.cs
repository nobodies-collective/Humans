using Humans.Base.Demo;
using Humans.Roles.Contracts;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;

namespace Humans.Teams.Services.Demo;

/// <summary>Two notes by an Infrastructure coordinator about one of its volunteers, for the active event.</summary>
internal sealed class VolunteerNotesDemoStory(
    IVolunteerNoteSeeding notes, ITeamService teams, IRoleService roles, ISettingsService settings) : IDemoStory
{
    private const string TeamKey = TeamsDemo.TeamKeyPrefix + "infrastructure";
    private const string NoteKeyPrefix = "volunteer-notes:note:";

    private static readonly string[] Texts =
    [
        "Met on a call. Has built stages before and can bring tools.",
        "Agreed with the other coordinators: yes, for the build crew.",
    ];

    public DemoStoryKey Key => new("volunteer-notes");

    public IReadOnlyList<DemoStoryKey> After => [TeamsDemo.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (settings.GetActiveEventSettings() is not { } activeEvent)
        {
            world.Report("volunteer-notes: no active event, so no notes were made. Create one in Settings, then top up.");
            return;
        }

        if (!(await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct)).TryGetValue(TeamKey, out var teamId)
            || await teams.GetTeamAsync(teamId, ct) is not { } team)
            return;

        var owner = TeamOwner.Of(teamId);
        var coordinators = (await roles.GetRolesAsync(ct)).FirstOrDefault(r => r.IsCoordinator && r.Owner == owner)?.Holders
            .Select(h => h.UserId).ToHashSet() ?? [];
        var volunteer = team.Members.Where(m => !coordinators.Contains(m.UserId)).MinBy(m => m.UserId);
        if (volunteer is null || coordinators.Count == 0)
            return;

        for (var i = 0; i < Texts.Length; i++)
        {
            var text = Texts[i];
            await world.EnsureAsync(
                $"{NoteKeyPrefix}{i}",
                notes.NoteExistsAsync,
                async (planned, token) =>
                {
                    await notes.SeedNoteAsync(planned, teamId, volunteer.UserId, activeEvent.Id, coordinators.Min(), text, token);
                    return planned;
                },
                ct);
        }
    }

    /// <summary>The notes themselves go when the cast story purges the volunteer's account.</summary>
    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var key in (await world.MadeAsync(NoteKeyPrefix, ct)).Keys)
            await world.MarkRetiredAsync(key, ct);
    }
}
