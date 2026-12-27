using Humans.Google.Services.Workspace;

namespace Humans.DemoData.Host;

internal sealed class PretendDrive : IDriveInventoryClient
{
    public bool IsConfigured => true;

    public Task<IReadOnlyList<InventoryDrive>> ListDrivesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<InventoryDrive>>([new("teams", "Departments", false, false), new("board", "Governance", false, false)]);

    public Task<IReadOnlyList<InventoryItem>> ListItemsAsync(string driveId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<InventoryItem>>(driveId is "teams" ?
        [
            new("art", "Creativity", "teams", true, false),
            new("grants", "Art grants", "art", true, true),
            new("brief", "Installation brief.pdf", "grants", false, true),
            new("plan", "Stage plan", "art", false, true),
            new("comms", "Comms", "teams", true, false),
            new("press", "Press kit", "comms", true, true),
            new("logo", "Logo.svg", "press", false, false),
            new("poster", "Poster proofs", "comms", true, true),
            new("ops", "Operations", "teams", true, false),
            new("list", "Supplier list", "ops", false, true),
        ] :
        [
            new("Actas-de-la-junta", "Board minutes", "board", true, true),
            new("Libro-de-socios", "Membership register", "board", false, false),
            new("Asambleas-generales", "Assemblies", "board", true, false),
            new("Cuentas-anuales", "Annual accounts", "board", true, false),
            new("Grupos-de-trabajo", "Workgroups", "board", true, true),
        ]);

    public Task<DrivePermissionListResult> ListPermissionsAsync(string fileId, CancellationToken ct) =>
        Task.FromResult(new DrivePermissionListResult(fileId switch
        {
            "press" => [new("link", "anyone", "reader", null, false)],
            "poster" => [new("printers", "domain", "reader", null, false) { Domain = "printers.example" }],
            "grants" => [new("studio", "user", "writer", "studio@example.org", false),
                new("member", "user", "reader", "volunteer@example.org", false)],
            "brief" => [new("link", "anyone", "reader", null, false) { Discoverable = true }],
            "plan" => [new("studio", "user", "commenter", "studio@example.org", false)],
            "list" => [new("supplier", "group", "reader", "suppliers@example.net", false)],
            "Actas-de-la-junta" => [new("chair", "user", "fileOrganizer", "chair@example.org", false)],
            "Grupos-de-trabajo" => [new("team", "group", "reader", "groups@nobodies.team", false)],
            _ => [],
        }, null));
}
