using Humans.Cantina.Contracts;
using Humans.Cantina.Data;
using Humans.Cantina.Domain;
using Humans.Gdpr.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Cantina.Services;

/// <summary>Owns dietary answers, merge handling, export and erasure. Never reads medical conditions.</summary>
internal sealed class DietaryProfileService(
    IDietaryProfileRepository repo,
    IUserService users,
    IClock clock) : IDietaryProfileManagement, IUserDataContributor, IUserMerge
{
    internal const string DietaryProfileSlice = "DietaryProfile";

    public async Task<DietaryProfileInfo?> GetDietaryProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var info = await users.GetUserInfoAsync(userId, ct);
        var resolvedId = info?.Id ?? userId;
        var row = await repo.GetAsync(resolvedId, ct);
        return row is not null ? ToInfo(row) : null;
    }

    public async Task<IReadOnlyDictionary<Guid, DietaryProfileInfo>> GetDietaryProfilesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        var result = new Dictionary<Guid, DietaryProfileInfo>();
        if (userIds.Count == 0) return result;

        // Keyed by the requested id, read through the merge chain, as IUserService.GetUserInfosAsync does.
        var infos = await users.GetUserInfosAsync(userIds, ct);
        var resolvedIds = userIds.Select(id => infos.TryGetValue(id, out var i) ? i.Id : id).Distinct().ToList();
        var rows = (await repo.GetManyAsync(resolvedIds, ct)).ToDictionary(r => r.UserId);
        foreach (var id in userIds.Distinct())
        {
            infos.TryGetValue(id, out var info);
            if (rows.TryGetValue(info?.Id ?? id, out var row)) result[id] = ToInfo(row);
        }
        return result;
    }

    public async Task<string?> SaveAsync(Guid userId, DietaryProfileInfo answers, CancellationToken ct = default)
    {
        var person = await users.GetUserInfoAsync(userId, ct);
        if (person is null)
            return "Cantina_Dietary_SaveFailed";

        var preference = string.IsNullOrWhiteSpace(answers.DietaryPreference) ? null : answers.DietaryPreference;
        if (preference is not null && !answers.HasPreference)
            return "Cantina_Dietary_SaveFailed";

        // The controller checks first, field-targeted; this is the backstop for other callers.
        var preferenceIsOther = string.Equals(preference, DietaryOptions.OtherOption, StringComparison.Ordinal);
        if (preferenceIsOther && string.IsNullOrWhiteSpace(answers.DietaryPreferenceOtherText))
            return "Cantina_Dietary_PreferenceOther_Required";
        if (answers.Allergies.Contains(DietaryOptions.OtherOption, StringComparer.Ordinal)
            && string.IsNullOrWhiteSpace(answers.AllergyOtherText))
            return "Cantina_Dietary_AllergyOther_Required";
        if (answers.Intolerances.Contains(DietaryOptions.OtherOption, StringComparer.Ordinal)
            && string.IsNullOrWhiteSpace(answers.IntoleranceOtherText))
            return "Cantina_Dietary_IntoleranceOther_Required";

        var allergies = answers.Allergies.Where(a => DietaryOptions.AllergyOptions.Contains(a, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        var intolerances = answers.Intolerances.Where(i => DietaryOptions.IntoleranceOptions.Contains(i, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        var preferenceOther = preferenceIsOther ? answers.DietaryPreferenceOtherText?.Trim() : null;
        var allergyOther = allergies.Contains(DietaryOptions.OtherOption) ? answers.AllergyOtherText?.Trim() : null;
        var intoleranceOther = intolerances.Contains(DietaryOptions.OtherOption) ? answers.IntoleranceOtherText?.Trim() : null;
        if (preferenceOther?.EnumerateRunes().Count() > 500
            || allergyOther?.EnumerateRunes().Count() > 500 || intoleranceOther?.EnumerateRunes().Count() > 500)
            return "Cantina_Dietary_OtherTextTooLong";

        await repo.UpsertAsync(new DietaryProfile
        {
            UserId = person.Id,
            DietaryPreference = preference,
            DietaryPreferenceOtherText = preferenceOther,
            Allergies = allergies,
            AllergyOtherText = allergyOther,
            Intolerances = intolerances,
            IntoleranceOtherText = intoleranceOther,
            DeclinedToAnswer = false,
            UpdatedAt = clock.GetCurrentInstant(),
        }, ct);
        return null;
    }

    public async Task<string?> DeclineAsync(Guid userId, CancellationToken ct = default)
    {
        var person = await users.GetUserInfoAsync(userId, ct);
        if (person is null)
            return "Cantina_Dietary_SaveFailed";

        await repo.UpsertAsync(new DietaryProfile
        {
            UserId = person.Id,
            DeclinedToAnswer = true,
            UpdatedAt = clock.GetCurrentInstant(),
        }, ct);
        return null;
    }

    private static DietaryProfileInfo ToInfo(DietaryProfile row) => new(
        row.UserId, row.DietaryPreference, row.Allergies, row.AllergyOtherText, row.Intolerances, row.IntoleranceOtherText,
        row.DeclinedToAnswer == true, row.DietaryPreferenceOtherText);

    public async Task ReassignAsync(
        Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now, CancellationToken ct)
    {
        _ = actorUserId;
        await repo.ReassignAsync(mergedFromUserId, mergedToUserId, now, ct);
    }

    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var profile = await GetDietaryProfileAsync(userId, ct);
        return [new UserDataSlice(DietaryProfileSlice, profile is null ? null : new
        {
            profile.DietaryPreference,
            profile.DietaryPreferenceOtherText,
            profile.Allergies,
            profile.AllergyOtherText,
            profile.Intolerances,
            profile.IntoleranceOtherText,
            profile.DeclinedToAnswer,
        })];
    }

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal) { [DietaryProfileSlice] = null };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    /// <summary>The legacy <c>user_profiles</c> food columns are erased by Users' profile erasure, which still owns them.</summary>
    public async Task EraseForUserAsync(Guid userId, CancellationToken ct) =>
        await repo.DeleteAsync(userId, ct);
}
