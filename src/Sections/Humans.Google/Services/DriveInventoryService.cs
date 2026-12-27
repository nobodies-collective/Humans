using Humans.Base.Caching;
using Humans.Base.Helpers;
using Humans.Base.Interfaces;
using Humans.Google.Contracts;
using Humans.Google.Services.Workspace;
using Humans.Users.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Google.Services;

internal sealed record DriveShare(string Recipient, ShareAudience Audience, string Access, Instant? ExpiresAt, bool DomainLink);

internal enum ShareAudience { Public, Link, Domain, ExternalGroup, Unknown, ExternalUser, Member, InternalGroup, Expected }

internal sealed record SharedItem(InventoryItem Item, string Teams, string? Restriction = null)
{
    public List<SharedItem> Children { get; } = [];
    public List<DriveShare> Shares { get; } = [];
}

internal sealed record DriveInventory(
    IReadOnlyList<SharedItem> Roots, IReadOnlyList<string> Drives, IReadOnlyList<string> Gaps,
    int ItemsChecked, int SharedItems, int Grants, int PublicGrants);

internal sealed record DriveInventoryReport(
    Instant? Started = null, Instant? Finished = null, string? Progress = null, string? Error = null,
    DriveInventory? Inventory = null)
{
    public bool Running => Started.HasValue && Finished is null;
}

internal sealed class DriveInventoryRun(ILogger<DriveInventoryRun> logger)
    : TrackedCache<string, DriveInventoryReport>("Google.DriveInventory", warmOnStartup: false, logger)
{
    private readonly Lock _gate = new();

    private DriveInventoryReport Current => TryGet(DriveInventoryService.JobId, out var report) ? report : new();

    public DriveInventoryReport Read(Instant now)
    {
        var report = Current;
        // Cron records the run before calling us. A failure there never enters ScanAsync.
        return report.Running && report.Progress is null && now - report.Started > Duration.FromMinutes(1)
            ? report with { Finished = now, Error = "Scan did not start. Check Cron, then retry." }
            : report;
    }

    public DriveInventoryReport? TryQueue(Instant now)
    {
        lock (_gate)
        {
            if (Read(now).Running) return null;
            var pending = new DriveInventoryReport(now);
            Publish(pending);
            return pending;
        }
    }

    public bool TryClaim(DriveInventoryReport pending)
    {
        lock (_gate)
        {
            // A retry replaces the pending report. A delayed callback belongs only to its own request.
            if (!ReferenceEquals(Current, pending)) return false;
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
        return run.Read(clock.GetCurrentInstant());
    }

    public async Task StartAsync()
    {
        var admin = await caller.RequireAdminAsync();
        if (!drive.IsConfigured || string.IsNullOrWhiteSpace(_domain) || run.TryQueue(clock.GetCurrentInstant()) is not { } pending)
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
        var drives = await drive.ListDrivesAsync(ct);
        if (drives.Count == 0)
            return scan with { Error = "No shared drives visible. Check the service account’s shared drive membership." };

        var load = await DriveAccessClaims.LoadClaimsAsync(sources, null, logger, ct);
        var claims = load.Claims.ToDictionary(c => c.FolderId, c => c.Claim, StringComparer.Ordinal);
        var missing = claims.Keys.ToHashSet(StringComparer.Ordinal);
        var listingFailed = false;
        var gaps = new List<string>();
        if (load.Partial)
            gaps.Add("Some team rosters were unavailable. Expected access could not be verified.");
        var roots = new List<SharedItem>();
        var shared = new List<SharedItem>();
        var itemCount = 0;
        var scanned = new List<string>();
        foreach (var root in drives.DistinctBy(d => d.Id, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            run.Publish(scan with { Progress = root.Name });
            var items = new Dictionary<string, InventoryItem>(StringComparer.Ordinal)
            {
                [root.Id] = new(root.Id, root.Name, null, true, true),
            };
            try
            {
                foreach (var file in await drive.ListItemsAsync(root.Id, ct))
                    items.TryAdd(file.Id, file);
                scanned.Add(root.Name);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                listingFailed = true;
                logger.LogError(ex, "Could not list files on shared drive {DriveId}", root.Id);
                gaps.Add($"{root.Name} — file listing failed. Only drive membership was checked.");
            }

            missing.ExceptWith(items.Keys);
            var restriction = root.DomainOnly ? "Domain only" : root.MembersOnly ? "Drive members only" : null;
            var tree = new SharedItem(items[root.Id], TeamNames(root.Id), restriction);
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
                shared.Add(node);
            }

            if (tree.Shares.Count > 0 || tree.Children.Count > 0) roots.Add(tree);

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
                    var next = new SharedItem(child, TeamNames(child.Id));
                    branches.Add(child.Id, next);
                    node.Children.Add(next);
                    node = next;
                }
                return node;
            }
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
        var inventory = new DriveInventory(roots, scanned, gaps, itemCount, shared.Count,
            shared.Sum(n => n.Shares.Count), shared.Sum(n => n.Shares.Count(s => s.Audience is ShareAudience.Public or ShareAudience.Link)));
        return scan with { Inventory = inventory };

        string TeamNames(string id) => string.Join(", ",
            (claims.GetValueOrDefault(id)?.LinkedTeams ?? []).Select(t => t.Name).Distinct(StringComparer.Ordinal));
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
            "domain" when string.Equals(p.Domain, _domain, StringComparison.OrdinalIgnoreCase) => null,
            "domain" when !string.IsNullOrWhiteSpace(p.Domain) => (p.Domain, ShareAudience.Domain),
            "user" when internalAddress || string.Equals(email, serviceEmail, StringComparison.OrdinalIgnoreCase) => null,
            "user" when !string.IsNullOrWhiteSpace(email) => (email, ShareAudience.ExternalUser),
            "group" when !string.IsNullOrWhiteSpace(email) =>
                (email, internalAddress ? ShareAudience.InternalGroup : ShareAudience.ExternalGroup),
            _ => ("Unknown recipient", ShareAudience.Unknown),
        };
        return target is { } t
            ? new DriveShare(t.Recipient, t.Audience, p.DirectRole ?? p.Role ?? "unknown", p.ExpiresAt,
                t.Audience == ShareAudience.Domain && !p.Discoverable)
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
