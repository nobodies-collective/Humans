using Humans.Audit.Contracts;
using Humans.Base.Helpers;
using Humans.Users.Contracts;

namespace Humans.Users.Services;

// Detection only; AccountMergeService.MergeAsync resolves.
internal sealed class DuplicateAccountService(
    IUserService userService,
    IAuditLogService auditLogService,
    IAuditViewerService auditViewer) : IDuplicateAccountService
{
    /// <summary>
    /// Job name on the flagging audit entries: the scan runs for whoever opens the admin
    /// queue, so no single human is its actor.
    /// </summary>
    internal const string ScanJobName = "DuplicateAccountScan";

    public async Task<IReadOnlyList<DuplicateAccountGroup>> DetectDuplicatesAsync(CancellationToken ct = default)
    {
        // In memory: avoids complex SQL for gmail/googlemail equivalence.
        var allInfos = await userService.GetAllUserInfosAsync(ct);
        var users = allInfos.Where(u => u.UserEmails.Count > 0).ToList();

        var emailToUsers = new Dictionary<string, List<(Guid UserId, string Address)>>(StringComparer.Ordinal);

        foreach (var u in users)
        {
            // Confirmed rows only: an address somebody typed and never confirmed proves nothing, and
            // anyone can type anyone's address.
            foreach (var ue in u.UserEmails.Where(e => e.IsVerified))
            {
                var ueNormalized = EmailNormalization.NormalizeForComparison(ue.Email);
                if (!emailToUsers.TryGetValue(ueNormalized, out var ueList))
                {
                    ueList = [];
                    emailToUsers[ueNormalized] = ueList;
                }
                ueList.Add((u.Id, ue.Email));
            }
        }

        var conflicts = emailToUsers
            .Where(kvp => kvp.Value.Select(x => x.UserId).Distinct().Count() > 1)
            .ToList();

        if (conflicts.Count == 0)
            return [];

        var pairGroups = new Dictionary<string, DuplicateAccountGroup>(StringComparer.Ordinal);
        var involvedUserIds = conflicts
            .SelectMany(c => c.Value.Select(x => x.UserId))
            .Distinct()
            .ToList();
        var involvedUserSet = involvedUserIds.ToHashSet();

        var infoMap = users.Where(u => involvedUserSet.Contains(u.Id))
            .ToDictionary(u => u.Id);

        foreach (var (_, entries) in conflicts)
        {
            var distinctUserIds = entries.Select(x => x.UserId).Distinct().ToList();

            for (var i = 0; i < distinctUserIds.Count; i++)
            {
                for (var j = i + 1; j < distinctUserIds.Count; j++)
                {
                    var id1 = distinctUserIds[i];
                    var id2 = distinctUserIds[j];
                    var pairKey = string.Compare(id1.ToString(), id2.ToString(), StringComparison.Ordinal) < 0
                        ? $"{id1}:{id2}"
                        : $"{id2}:{id1}";

                    if (pairGroups.ContainsKey(pairKey))
                        continue;

                    pairGroups[pairKey] = new DuplicateAccountGroup
                    {
                        SharedEmail = entries[0].Address,
                        Accounts =
                        [
                            BuildAccountInfo(infoMap[id1]),
                            BuildAccountInfo(infoMap[id2]),
                        ],
                    };
                }
            }
        }

        var groups = pairGroups.Values.ToList();
        await FlagNewPairsAsync(groups, ct);
        return groups;
    }

    // Flagging is automation the Board must see. One entry per pair, keyed on the lower id so
    // the dedupe read has one key; the higher id is the related entity.
    private async Task FlagNewPairsAsync(IReadOnlyList<DuplicateAccountGroup> groups, CancellationToken ct)
    {
        foreach (var group in groups)
        {
            var ids = group.Accounts.Select(a => a.UserId).OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
            var low = ids[0];
            var high = ids[1];
            var flagged = await auditViewer.GetFilteredAsync(
                subjectType: AuditSubjectTypes.User, subjectId: low, userId: null,
                actions: [UsersAuditActions.DuplicateAccountFlagged.Name], limit: 100, ct: ct);
            if (flagged.Any(e => e.TargetId == high))
                continue;

            await auditLogService.LogAsync(
                UsersAuditActions.DuplicateAccountFlagged, AuditSubjectTypes.User, low,
                "Flagged as a duplicate-account candidate: shares an email address with another account.",
                ScanJobName,
                targetId: high, targetType: AuditSubjectTypes.User);
        }
    }

    private static DuplicateAccountInfo BuildAccountInfo(UserInfo info) => new()
    {
        UserId = info.Id,
        Email = info.Email,
        MembershipStatus = info.Profile is null ? null
            : info.IsSuspended ? "Suspended"
            : info.State == UserState.Active ? "Active" : "Pending",
        LastSignIn = info.LastSignInAt,
        CreatedAt = info.CreatedAt,
        HasProfile = info.Profile is not null,
    };
}
