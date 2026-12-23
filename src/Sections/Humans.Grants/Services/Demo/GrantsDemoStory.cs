using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Grants.Domain;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;

namespace Humans.Grants.Services.Demo;

internal sealed class GrantsDemoStory(GrantService grants, ISettingsService events, IUserService users) : IDemoStory
{
    private const string ProgramPrefix = "grants:program:";
    private const string GrantPrefix = "grants:grant:";

    public DemoStoryKey Key => new("grants");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var evt = events.GetActiveEventSettings();
        if (evt is null)
        {
            world.Report("grants: choose an active event before topping up.");
            return;
        }
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var people = new List<Guid>();
        foreach (var number in new[] { 11, 12, 13 })
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(number), out var id) || !await IsFakeAsync(id, ct))
            {
                world.Report("grants: notices require three unchanged fake cast recipients.");
                return;
            }
            people.Add(id);
        }
        var programId = await world.EnsureAsync($"{ProgramPrefix}{evt.Id:N}",
            async (id, token) => await grants.GetProgramAsync(id, token) is not null,
            async (id, token) => RequireValue(await grants.CreateProgramAsync(new ProgramSave(
                "Demo crew welcome", "a demo welcome pack", "Synthetic grants for local screen reviews.",
                evt.Id, GrantIssuer.Managers, null, null, GrantProgramStatus.Open, []), world.ActorUserId, id, token)), ct);
        var today = grants.Today;
        foreach (var (state, recipient, expiry) in new[]
                 {
                     ("active", people[0], today.PlusDays(30)),
                     ("expired", people[1], today.PlusDays(-1)),
                     ("revoked", people[2], today.PlusDays(30)),
                 })
        {
            await world.EnsureAsync($"{GrantPrefix}{evt.Id:N}:{state}",
                async (id, token) => (await grants.GetProgramAsync(programId, token))?.Grants.Any(g => g.Id == id) == true,
                async (id, token) =>
                {
                    var created = RequireValue(await grants.IssueForDemoAsync(programId, recipient, expiry,
                        world.ActorUserId, id, token));
                    var current = (await grants.GetProgramAsync(programId, token))!.Grants.Single(g => g.Id == created);
                    if (string.Equals(state, "revoked", StringComparison.Ordinal) && current.RevokedAt is null)
                        RequireSuccess(await grants.RevokeGrantAsync(programId, created, "Demo grant retired.", world.ActorUserId, token));
                    return created;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var made = await world.MadeAsync("grants:", ct);
        var programs = await grants.GetProgramsAsync(ct);
        foreach (var (key, id) in made)
        {
            try
            {
                if (key.StartsWith(GrantPrefix, StringComparison.Ordinal))
                {
                    var grant = programs.SelectMany(p => p.Grants).FirstOrDefault(g => g.Id == id);
                    if (grant is { RevokedAt: null })
                    {
                        if (!await IsFakeAsync(grant.UserId, ct))
                        {
                            await world.MarkLeftBehindAsync(key, "The holder is no longer an unchanged fake cast recipient.", ct);
                            continue;
                        }
                        var result = await grants.RevokeGrantAsync(grant.ProgramId, id, "Demo world reset.", world.ActorUserId, ct);
                        if (result.Refusal is not null)
                        {
                            await world.MarkLeftBehindAsync(key, result.Refusal, ct);
                            continue;
                        }
                    }
                }
                else if (key.StartsWith(ProgramPrefix, StringComparison.Ordinal)
                         && programs.FirstOrDefault(p => p.Id == id) is { Status: GrantProgramStatus.Open } program)
                {
                    var result = await grants.UpdateProgramAsync(id, new ProgramSave(program.Name, program.Entitles,
                        program.Description, program.EventSettingsId, program.IssuedBy, program.SourceKey,
                        program.GrantsExpireOn, GrantProgramStatus.Closed, program.ManagerUserIds), world.ActorUserId, ct);
                    if (result.Refusal is not null)
                    {
                        await world.MarkLeftBehindAsync(key, result.Refusal, ct);
                        continue;
                    }
                }
                await world.MarkRetiredAsync(key, ct);
            }
            catch (AccessDeniedException)
            {
                await world.MarkLeftBehindAsync(key, "The initiating actor can no longer manage this record.", ct);
            }
        }
    }

    private async Task<bool> IsFakeAsync(Guid id, CancellationToken ct) =>
        await users.GetUserInfoAsync(id, ct) is { IsFake: true } person && person.Id == id;

    private static Guid RequireValue(GrantMutationResult<Guid> result)
    {
        RequireSuccess(result);
        return result.Value;
    }

    private static void RequireSuccess(GrantMutationResult result)
    {
        if (result.Refusal is not null)
            throw new InvalidOperationException($"Could not seed grants: {result.Refusal}");
    }
}
