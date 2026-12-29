namespace Humans.Google.Services.Workspace;

/// <summary>Listing a drive must either finish every page or fail. An empty list means no visible items.</summary>
internal interface IDriveInventoryClient
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<InventoryDrive>> ListDrivesAsync(CancellationToken ct);
    Task<IReadOnlyList<InventoryItem>> ListItemsAsync(string driveId, CancellationToken ct);
    Task<DrivePermissionListResult> ListPermissionsAsync(string fileId, CancellationToken ct);
}

internal sealed record InventoryDrive(string Id, string Name, bool DomainOnly, bool MembersOnly);

internal sealed record InventoryItem(
    string Id, string Name, string? ParentId, bool IsFolder, bool CheckPermissions, bool CanListChildren = true);
