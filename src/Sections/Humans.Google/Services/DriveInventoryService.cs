using Humans.Base.Caching;
using Humans.Base.Helpers;
using Humans.Base.Interfaces;
using Humans.Google.Contracts;
using Humans.Google.Services.Workspace;
using Humans.Users.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Google.Services;

internal sealed record DriveShare(string Recipient, ShareAudience Audience, string Access, Instant? ExpiresAt, bool DomainLink)
{
    public bool Writer => DrivePermissionRoleMapper.Parse(Access) >= DrivePermissionLevel.Contributor;

    public string Category => Audience switch
    {
        ShareAudience.Public or ShareAudience.Link => "Open",
        ShareAudience.InternalUser or ShareAudience.InternalDomain => "Internal",
        ShareAudience.InternalGroup or ShareAudience.Unknown => "Unverified",
        _ => "External",
    };

    public SharePriority Priority => Audience switch
    {
        ShareAudience.Public or ShareAudience.Link => SharePriority.High,
        ShareAudience.Expected => SharePriority.Lower,
        ShareAudience.InternalUser or ShareAudience.InternalDomain when DrivePermissionRoleMapper.Parse(Access) is not null => SharePriority.Lower,
        _ when Category is "External" && Writer => SharePriority.High,
        _ => SharePriority.Review,
    };
}

internal enum SharePriority { High, Review, Lower }

internal enum ShareAudience
{
    Public, Link, Domain, ExternalGroup, Unknown, ExternalUser, Member, InternalGroup, Expected, InternalUser, InternalDomain,
}

internal sealed record SharedItem(InventoryItem Item, string Teams, string? Restriction = null)
{
    public int GapCount { get; set; }
    public List<DriveShare> Shares { get; } = [];
}

internal sealed record DriveInventory(
    Instant ScannedAt, IReadOnlyList<SharedItem> Items, IReadOnlyList<string> Gaps, int ItemsChecked);

internal sealed record DriveInventoryReport(
    Instant? Started = null, Instant? Finished = null, string? Progress = null, string? Error = null,
    DriveInventory? Inventory = null)
{
    public bool Running => Started.HasValue && Finished is null;
}

internal sealed class DriveInventoryRun(IClock clock, ILogger<DriveInventoryRun> logger)
    : TrackedCache<string, DriveInventoryReport>("Google.DriveInventory", warmOnStartup: false, logger)
{
    private readonly Lock _gate = new();

    public DriveInventoryReport Read()
    {
        lock (_gate) return CurrentAt(clock.GetCurrentInstant());
    }

    // Cron may stall before entering ScanAsync. Expire the request under the same lock as its claim.
    private DriveInventoryReport CurrentAt(Instant now)
    {
        if (!TryGet(DriveInventoryService.JobId, out var report)) return new();
        if (report.Running && report.Progress is null && now - report.Started > Duration.FromMinutes(1))
        {
            report = report with { Finished = now, Error = "Scan did not start. Check Cron, then retry." };
            Publish(report);
        }
        return report;
    }

    public DriveInventoryReport? TryQueue()
    {
        lock (_gate)
        {
            var now = clock.GetCurrentInstant();
            var current = CurrentAt(now);
            if (current.Running) return null;
            var pending = new DriveInventoryReport(now, Inventory: current.Inventory);
            Publish(pending);
            return pending;
        }
    }

    public bool TryClaim(DriveInventoryReport pending)
    {
        lock (_gate)
        {
            // A retry replaces the pending report. A delayed callback belongs only to its own request.
            if (!ReferenceEquals(CurrentAt(clock.GetCurrentInstant()), pending)) return false;
            Publish(pending with { Progress = "shared drives" });
            return true;
        }
    }

    public void Publish(DriveInventoryReport report) => Set(DriveInventoryService.JobId, report);
}

internal sealed class DriveInventoryService(
    IDriveInventoryClient drive,
    ITeamResourceGoogleClient account,
    IOptions<GoogleWorkspaceOptions> options,
    IEnumerable<IGoogleDriveAccessSource> sources,
    IUserService users,
    IWorkspaceIdentityManagement identities,
    IUserEmailService emails,
    GoogleCaller caller,
    ICronRunNow cron,
    DriveInventoryRun run,
    IClock clock,
    ILogger<DriveInventoryService> logger) : IApplicationService
{
    internal const string JobId = "google-drive-inventory";
    private readonly string _domain = options.Value.Domain;

    public async Task<DriveInventoryReport> GetReportAsync()
    {
        await caller.RequireAdminAsync();
        if (!drive.IsConfigured || string.IsNullOrWhiteSpace(_domain))
            return new(Error: "Check the Google Workspace domain and service account in Configuration.");
        return run.Read();
    }

    public async Task StartAsync()
    {
        var admin = await caller.RequireAdminAsync();
        if (!drive.IsConfigured || string.IsNullOrWhiteSpace(_domain) || run.TryQueue() is not { } pending)
            return;

        try
        {
            cron.Run<DriveInventoryService>(JobId, (service, ct) => service.ScanAsync(pending, ct));
            logger.LogInformation("Admin {AdminId} requested the Drive sharing inventory", admin);
        }
        catch
        {
            if (run.TryClaim(pending))
                run.Publish(pending with { Finished = clock.GetCurrentInstant(), Error = "Could not start the scan. Check Cron." });
            throw;
        }
    }

    private async Task ScanAsync(DriveInventoryReport scan, CancellationToken ct)
    {
        if (!run.TryClaim(scan)) return;
        try
        {
            var result = await ReadDrivesAsync(scan, ct);
            run.Publish(result with { Finished = clock.GetCurrentInstant() });
        }
        catch
        {
            run.Publish(scan with { Finished = clock.GetCurrentInstant(), Error = "Scan failed. Check Google credentials and the run in Cron, then retry." });
            throw;
        }
    }

    private async Task<DriveInventoryReport> ReadDrivesAsync(DriveInventoryReport scan, CancellationToken ct)
    {
        var serviceEmail = await account.GetServiceAccountEmailAsync(ct);
        var drives = (await drive.ListDrivesAsync(ct)).DistinctBy(d => d.Id, StringComparer.Ordinal).ToList();
        if (drives.Count == 0)
            return scan with { Error = "No shared drives visible. Check the service account’s shared drive membership." };

        var load = await DriveAccessClaims.LoadClaimsAsync(sources, null, logger, ct);
        var claims = load.Claims.ToDictionary(c => c.FolderId, c => c.Claim, StringComparer.Ordinal);
        var missing = claims.Keys.ToHashSet(StringComparer.Ordinal);
        var listingFailed = false;
        var gaps = new List<string>();
        if (load.Partial)
            gaps.Add("Some team rosters were unavailable. Expected access could not be verified.");
        var shared = new List<SharedItem>();
        var itemCount = 0;
        var driveNumber = 0;
        foreach (var root in drives)
        {
            ct.ThrowIfCancellationRequested();
            run.Publish(scan with { Progress = $"{root.Name} · {++driveNumber} of {drives.Count}" });
            var result = await ReadDriveAsync(root, serviceEmail, TeamNames, ct);
            missing.ExceptWith(result.ItemIds);
            listingFailed |= result.ListingFailed;
            shared.AddRange(result.Shared);
            gaps.AddRange(result.Gaps);
            itemCount += result.ItemCount;
        }

        // Claims carry no drive id, so an unlisted drive could account for any unseen item.
        if (!listingFailed)
        {
            foreach (var id in missing)
            {
                var name = claims[id].ResourceName;
                if (string.IsNullOrWhiteSpace(name))
                    name = TeamNames(id) is { Length: > 0 } teams ? $"Item linked to {teams}" : "Linked item";
                gaps.Add($"{name} — missing from visible shared drives.");
            }
        }

        await MatchMembersAsync(shared, load, ct);
        if (gaps.Count > 0)
            logger.LogWarning("Drive sharing inventory had {Count} coverage gaps", gaps.Count);
        return scan with { Inventory = new DriveInventory(clock.GetCurrentInstant(), shared, gaps, itemCount) };

        string TeamNames(string id) => string.Join(", ",
            (claims.GetValueOrDefault(id)?.LinkedTeams ?? []).Select(t => t.Name).Distinct(StringComparer.Ordinal));
    }

    private sealed record DriveScan(
        IReadOnlyCollection<string> ItemIds, IReadOnlyList<SharedItem> Shared, IReadOnlyList<string> Gaps,
        int ItemCount, bool ListingFailed);

    private async Task<DriveScan> ReadDriveAsync(
        InventoryDrive root, string serviceEmail, Func<string, string> teamNames, CancellationToken ct)
    {
        var gaps = new List<string>();
        var shared = new List<SharedItem>();
        var itemCount = 0;
        var listingFailed = false;
        var items = new Dictionary<string, InventoryItem>(StringComparer.Ordinal)
        {
            [root.Id] = new(root.Id, root.Name, null, true, true),
        };
        try
        {
            foreach (var file in await drive.ListItemsAsync(root.Id, ct))
                items.TryAdd(file.Id, file);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            listingFailed = true;
            logger.LogError(ex, "Could not list files on shared drive {DriveId}", root.Id);
            gaps.Add($"{root.Name} — file listing failed. Only drive membership was checked.");
        }

        var restriction = root.DomainOnly ? "Domain only" : root.MembersOnly ? "Drive members only" : null;
        var tree = new SharedItem(items[root.Id], teamNames(root.Id), restriction);
        shared.Add(tree);
        var branches = new Dictionary<string, SharedItem>(StringComparer.Ordinal) { [root.Id] = tree };
        foreach (var item in items.Values)
        {
            ct.ThrowIfCancellationRequested();
            if (item.IsFolder && !item.CanListChildren)
                gaps.Add($"{root.Name} / {item.Name} — folder contents unavailable.");
            if (!item.CheckPermissions)
            {
                itemCount++;
                continue;
            }

            var result = await drive.ListPermissionsAsync(item.Id, ct);
            if (result.Permissions is null)
            {
                var reason = result.Error?.StatusCode == 403 ? "access denied" : "permissions unavailable";
                gaps.Add($"{root.Name} / {item.Name} — {reason}.");
                continue;
            }

            itemCount++;
            var grants = result.Permissions.Select(p => Describe(p, serviceEmail)).OfType<DriveShare>().ToList();
            if (grants.Count == 0) continue;

            var node = Include(item);
            node.Shares.AddRange(grants);
        }

        tree.GapCount = gaps.Count;

        // Materialise only paths leading to a direct grant. Google may list children before parents.
        SharedItem Include(InventoryItem item)
        {
            if (branches.TryGetValue(item.Id, out var existing)) return existing;
            var path = new Stack<InventoryItem>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (!branches.ContainsKey(item.Id))
            {
                path.Push(item);
                seen.Add(item.Id);
                if (item.ParentId is not { } id || seen.Contains(id) || !items.TryGetValue(id, out var parent))
                {
                    gaps.Add($"{root.Name} / {item.Name} — parent path unavailable. Shown at the drive root.");
                    item = tree.Item;
                    break;
                }
                item = parent;
            }

            var node = branches[item.Id];
            foreach (var child in path)
            {
                var next = new SharedItem(child with { ParentId = node.Item.Id }, teamNames(child.Id));
                branches.Add(child.Id, next);
                shared.Add(next);
                node = next;
            }
            return node;
        }

        return new(items.Keys, shared, gaps, itemCount, listingFailed);
    }

    private DriveShare? Describe(DrivePermission p, string serviceEmail)
    {
        if (p.Deleted || !p.HasDirectComponent || p.ExpiresAt <= clock.GetCurrentInstant())
            return null;

        var email = p.EmailAddress;
        var internalAddress = email?.EndsWith("@" + _domain, StringComparison.OrdinalIgnoreCase) == true;
        (string Recipient, ShareAudience Audience)? target = p.Type switch
        {
            "anyone" => p.Discoverable ? ("Anyone on the web", ShareAudience.Public) : ("Anyone with the link", ShareAudience.Link),
            "domain" when !string.IsNullOrWhiteSpace(p.Domain) =>
                (p.Domain, string.Equals(p.Domain, _domain, StringComparison.OrdinalIgnoreCase) ? ShareAudience.InternalDomain : ShareAudience.Domain),
            "user" when string.Equals(email, serviceEmail, StringComparison.OrdinalIgnoreCase) => null,
            "user" when internalAddress => (email!, ShareAudience.InternalUser),
            "user" when !string.IsNullOrWhiteSpace(email) => (email, ShareAudience.ExternalUser),
            "group" when !string.IsNullOrWhiteSpace(email) =>
                (email, internalAddress ? ShareAudience.InternalGroup : ShareAudience.ExternalGroup),
            _ => ("Unknown recipient", ShareAudience.Unknown),
        };
        return target is { } t
            ? new DriveShare(t.Recipient, t.Audience, p.DirectRole ?? p.Role ?? "unknown", p.ExpiresAt,
                t.Audience is ShareAudience.Domain or ShareAudience.InternalDomain && !p.Discoverable)
            : null;
    }

    private async Task MatchMembersAsync(List<SharedItem> shared, DriveAccessClaims.ClaimLoad load, CancellationToken ct)
    {
        var addresses = shared.SelectMany(n => n.Shares).Where(s => s.Audience == ShareAudience.ExternalUser)
            .Select(s => s.Recipient).Distinct(GmailAliasEmailComparer.Instance).ToArray();
        if (addresses.Length == 0) return;
        var known = UserEmailMatchOwner.ByEmail((await emails.MatchByEmailsAsync(addresses, ct)).Where(m => m.IsVerified));
        var members = await GoogleSyncMemberHydration.LoadAsync(
            [.. load.Claims.SelectMany(c => c.Access.Keys).Distinct()], users, identities, ct);
        var overrides = await identities.GetDriveEmailsAsync(ct);
        var claims = load.Claims.ToDictionary(c => c.FolderId, StringComparer.Ordinal);
        foreach (var node in shared)
        {
            if (!node.Shares.Exists(s => s.Audience == ShareAudience.ExternalUser)) continue;
            var levels = new Dictionary<string, DrivePermissionLevel>(GmailAliasEmailComparer.Instance);
            if (!load.Partial && claims.TryGetValue(node.Item.Id, out var claim))
            {
                foreach (var (id, level) in claim.Access)
                {
                    if (!members.TryGetValue(id, out var member)) continue;
                    var email = DrivePlusAddressFallback.Apply(overrides, id, member.IdentityEmail, member.Email);
                    if (level > levels.GetValueOrDefault(email)) levels[email] = level;
                }
            }

            for (var i = 0; i < node.Shares.Count; i++)
            {
                var share = node.Shares[i];
                if (share.Audience != ShareAudience.ExternalUser) continue;
                // A separate grant on a child survives losing the parent's access. Only the exact item counts.
                if (levels.TryGetValue(share.Recipient, out var level) && DrivePermissionRoleMapper.Parse(share.Access) <= level)
                    node.Shares[i] = share with { Audience = ShareAudience.Expected };
                else if (known.ContainsKey(share.Recipient))
                    node.Shares[i] = share with { Audience = ShareAudience.Member };
            }
        }
    }
}
