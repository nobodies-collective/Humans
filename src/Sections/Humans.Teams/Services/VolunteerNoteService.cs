using Humans.Base.Attributes;
using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Humans.Teams.Domain;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Teams.Services;

/// <summary>Coordinators' notes about a volunteer, for the active event.</summary>
internal interface IVolunteerNoteService : IApplicationService
{
    /// <summary>
    /// One panel per team the caller coordinates that the volunteer is in or has asked to join, by team name, with
    /// the newest note first. Empty for the caller's own profile and while no event is active.
    /// </summary>
    Task<IReadOnlyList<VolunteerNotePanel>> GetPanelsAsync(Guid volunteerId, CancellationToken ct = default);

    /// <summary>Throws <see cref="AccessDeniedException"/> when the caller has no panel for that team and volunteer.</summary>
    Task AddAsync(Guid teamId, Guid volunteerId, string text, CancellationToken ct = default);
}

/// <summary>The writes of the demo story, on behalf of the people in it. Checks no permission.</summary>
[InternalContract]
internal interface IVolunteerNoteSeeding : IApplicationService
{
    Task<bool> NoteExistsAsync(Guid noteId, CancellationToken ct = default);

    /// <summary>Does nothing when the note is already there.</summary>
    Task SeedNoteAsync(
        Guid noteId, Guid teamId, Guid volunteerId, Guid eventSettingsId, Guid authorId, string text,
        CancellationToken ct = default);
}

internal sealed record VolunteerNotePanel(Guid TeamId, string TeamName, IReadOnlyList<VolunteerNoteInfo> Notes);

internal sealed record VolunteerNoteInfo(Guid AuthorId, Instant CreatedAt, string Text);

internal sealed class VolunteerNoteService(
    ITeamRepository repo,
    ITeamService teams,
    IRoleService roles,
    IUserService users,
    ISettingsService settings,
    ICurrentUserContext caller,
    IClock clock) : IVolunteerNoteService, IVolunteerNoteSeeding
{
    public async Task<IReadOnlyList<VolunteerNotePanel>> GetPanelsAsync(Guid volunteerId, CancellationToken ct = default)
    {
        if (await FindScopeAsync(volunteerId, ct) is not { Teams.Count: > 0 } scope)
            return [];

        var notes = (await repo.GetVolunteerNotesAsync(scope.VolunteerId, ct))
            .Where(n => n.EventSettingsId == scope.EventId)
            .OrderByDescending(n => n.CreatedAt)
            .ToLookup(n => n.TeamId, n => new VolunteerNoteInfo(n.CreatedByUserId, n.CreatedAt, n.Text));

        return [.. scope.Teams
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(t => new VolunteerNotePanel(t.Id, t.Name, [.. notes[t.Id]]))];
    }

    public async Task AddAsync(Guid teamId, Guid volunteerId, string text, CancellationToken ct = default)
    {
        var authorId = caller.RequireUserId();
        if (await FindScopeAsync(volunteerId, ct) is not { } scope || scope.Teams.All(t => t.Id != teamId))
            throw new AccessDeniedException();

        // Browsers post CRLF but count a line break as one character against the field's limit.
        text = text.ReplaceLineEndings("\n").Trim();
        // A double click on Add posts the same note twice.
        var newest = (await repo.GetVolunteerNotesAsync(scope.VolunteerId, ct))
            .Where(n => n.TeamId == teamId && n.EventSettingsId == scope.EventId)
            .MaxBy(n => n.CreatedAt);
        var now = clock.GetCurrentInstant();
        if (newest?.CreatedByUserId == authorId
            && now - newest.CreatedAt < Duration.FromMinutes(1)
            && string.Equals(newest.Text, text, StringComparison.Ordinal))
            return;

        await repo.AddVolunteerNoteAsync(new VolunteerNote
        {
            TeamId = teamId,
            UserId = scope.VolunteerId,
            EventSettingsId = scope.EventId,
            Text = text,
            CreatedAt = now,
            CreatedByUserId = authorId,
        }, ct);
    }

    public Task<bool> NoteExistsAsync(Guid noteId, CancellationToken ct = default) =>
        repo.VolunteerNoteExistsAsync(noteId, ct);

    public async Task SeedNoteAsync(
        Guid noteId, Guid teamId, Guid volunteerId, Guid eventSettingsId, Guid authorId, string text,
        CancellationToken ct = default)
    {
        if (await repo.VolunteerNoteExistsAsync(noteId, ct))
            return;
        await repo.AddVolunteerNoteAsync(new VolunteerNote
        {
            Id = noteId,
            TeamId = teamId,
            UserId = volunteerId,
            EventSettingsId = eventSettingsId,
            Text = text,
            CreatedAt = clock.GetCurrentInstant(),
            CreatedByUserId = authorId,
        }, ct);
    }

    private sealed record Scope(Guid VolunteerId, Guid EventId, IReadOnlyList<TeamInfo> Teams);

    private async Task<Scope?> FindScopeAsync(Guid volunteerId, CancellationToken ct)
    {
        if (caller.UserId is not { } viewerId
            || settings.GetActiveEventSettings() is not { } activeEvent
            || await users.GetUserInfoAsync(volunteerId, ct) is not { } volunteer
            || volunteer.AllUserIds.Contains(viewerId))
            return null;

        // From Roles, not TeamMember.Role: that copy lags, and a dropped coordinator must lose the notes at once.
        var roleOwners = (await roles.GetRolesAsync(ct))
            .Where(r => r.IsCoordinator && r.Holders.Any(h => h.UserId == viewerId))
            .Select(r => r.Owner)
            .ToHashSet();
        var teamsById = await teams.GetTeamsAsync(ct);
        var coordinated = teamsById.Values.Where(t => !t.IsSystemTeam && Coordinates(t)).ToList();
        if (coordinated.Count == 0)
            return null;

        var requested = (await repo.GetAllJoinRequestsForUserAsync(volunteer.Id, ct))
            .Where(r => r.Status == TeamJoinRequestStatus.Pending)
            .Select(r => r.TeamId)
            .ToHashSet();
        return new(volunteer.Id, activeEvent.Id,
            [.. coordinated.Where(t => requested.Contains(t.Id) || t.Members.Any(m => m.UserId == volunteer.Id))]);

        bool Coordinates(TeamInfo team) =>
            team.IsActive && (roleOwners.Contains(TeamOwner.Of(team.Id))
                || (team.ParentTeamId is { } parentId && teamsById.TryGetValue(parentId, out var parent) && Coordinates(parent)));
    }
}
