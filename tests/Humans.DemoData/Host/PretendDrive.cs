using System.Globalization;
using Humans.Google.Services.Workspace;

namespace Humans.DemoData.Host;

internal sealed class PretendDrive : IDriveInventoryClient
{
    public bool IsConfigured => true;

    public Task<IReadOnlyList<InventoryDrive>> ListDrivesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<InventoryDrive>>([
            new("teams", "Departments", false, false), new("production", "Production", false, false),
            new("finance", "Finance", false, false), new("board", "Governance", false, true),
            new("archive", "Archive", false, false),
        ]);

    public Task<IReadOnlyList<InventoryItem>> ListItemsAsync(string driveId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<InventoryItem>>(driveId switch
        {
            "teams" =>
            [
                new("art", "Creativity", "teams", true, false),
                new("grants", "Art grants", "art", true, true),
                new("brief", "Installation brief.pdf", "grants", false, true),
                new("jury", "Artist shortlist.xlsx", "grants", false, true),
                new("agreements", "Grant agreements.pdf", "grants", false, true),
                new("plan", "Site plan.pdf", "grants", false, true),
                new("workshop", "Workshop notes.docx", "grants", false, true),
                .. Files("proof", "Print proof", "grants", 18),
                .. Files("artwork", "Artwork", "grants", 8),
                new("gallery", "Exhibition", "art", true, true),
                .. Files("print", "Exhibit", "gallery", 20),
                new("comms", "Comms", "teams", true, false),
                new("press", "Press kit", "comms", true, true),
                new("logo", "Logo.svg", "press", false, false),
                new("poster", "Poster proofs", "comms", true, true),
                .. Files("press", "Press photo", "press", 58),
                new("hosts", "Participation", "teams", true, false),
                .. Files("hosts", "Welcome pack", "hosts", 43),
            ],
            "production" =>
            [
                new("logistics", "Logistics", "production", true, false),
                new("freight", "Freight records", "logistics", true, false, false),
                new("list", "Supplier list", "logistics", false, true),
                new("delivery", "Delivery instructions.pdf", "logistics", false, true),
                .. Files("notes", "Delivery note", "logistics", 40),
                .. Files("sound", "Equipment list", "production", 62),
            ],
            "finance" =>
            [
                new("budget", "Budgets", "finance", true, false),
                new("receipts", "Receipts", "finance", true, true),
                .. Files("cost", "Proposed budget", "budget", 31),
                .. Files("ledger", "Ledger", "finance", 47),
            ],
            "board" =>
            [
                new("Actas-de-la-junta", "Board minutes", "board", true, true),
                new("Libro-de-socios", "Membership register", "board", false, false),
                new("Asambleas-generales", "Assemblies", "board", true, false),
                new("Cuentas-anuales", "Annual accounts", "board", true, false),
                new("Grupos-de-trabajo", "Workgroups", "board", true, true),
                .. Files("minutes", "Minutes", "Actas-de-la-junta", 32),
                .. Files("motion", "Motion", "Asambleas-generales", 24),
            ],
            _ =>
            [
                new("photos", "Photography", "archive", true, false),
                .. Files("photo", "Photo release", "photos", 32),
            ],
        });

    private static IEnumerable<InventoryItem> Files(string id, string name, string parent, int count) =>
        Enumerable.Range(1, count).Select(i => new InventoryItem($"{id}-{i}", string.Create(CultureInfo.InvariantCulture, $"{name} {i:00}.pdf"), parent, false, true));

    public Task<DrivePermissionListResult> ListPermissionsAsync(string fileId, CancellationToken ct)
    {
        if (fileId is "receipts")
            return Task.FromResult(new DrivePermissionListResult(null, new GoogleClientError(403, "Access denied")));

        var parts = fileId.Split('-');
        var series = parts[0];
        return Task.FromResult(new DrivePermissionListResult(fileId switch
        {
            "press" or "brief" => [new("link", "anyone", "reader", null, false)],
            "poster" => [new("printers", "domain", "reader", null, false) { Domain = "printers.example" }],
            "grants" => [new("studio", "user", "writer", "studio@example.org", false),
                new("art", "user", "fileOrganizer", "arts@nobodies.team", false)],
            "gallery" or "delivery" => [new("studio", "user", "writer", "studio@example.org", false)],
            "jury" => [new("jury", "user", "writer", "jury@example.org", false)],
            "agreements" => [new("group", "group", "reader", "group-arts@nobodies.team", false)],
            "plan" => [new("studio", "user", "commenter", "studio@example.org", false)],
            "workshop" => [new("trainer", "user", "reader", "alex@example.net", false)],
            "list" => [new("supplier", "group", "reader", "suppliers@example.net", false)],
            "Actas-de-la-junta" => [new("chair", "user", "fileOrganizer", "chair@example.org", false)],
            "Grupos-de-trabajo" => [new("team", "group", "reader", "groups@nobodies.team", false)],
            _ when series is "proof" => [new("prepress", "user", "reader", "prepress@example.net", false)],
            _ when series is "artwork" => [new("art", "user", "reader", "arts@nobodies.team", false)],
            _ when fileId.EndsWith("-1", StringComparison.Ordinal) => [new("public", "anyone", "reader", null, false) { Discoverable = true }],
            _ when fileId.EndsWith("-2", StringComparison.Ordinal) => [new("editor", "user", "writer", $"{series}@example.net", false)],
            _ when fileId.EndsWith("-3", StringComparison.Ordinal) => [new("group", "group", "reader", $"{series}@nobodies.team", false)],
            _ when parts.Length == 2 && int.TryParse(parts[1], CultureInfo.InvariantCulture, out var n) =>
                [new("viewer", "user", "reader", n <= 12 ? $"{series}@example.org" : $"{series}-team@nobodies.team", false)],
            _ => [],
        }, null));
    }
}
