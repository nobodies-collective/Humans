namespace Humans.Camps.Contracts;

/// <summary>The permission keys Camps checks on a camp, declared by its <c>Section</c>.</summary>
public static class CampsPermissions
{
    /// <summary>Manage the camp: its details, seasons, members and images. Its leads hold it on their camp and Camps Admin on every camp.</summary>
    public const string Manage = "Camp.Manage";
}
