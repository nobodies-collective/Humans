using Humans.Email.Contracts;
using Humans.Notifications.Contracts;

namespace Humans.Roles;

/// <summary>The notification sources this section emits. Names are stored on rows: never change one.</summary>
internal sealed class RolesNotificationSources : NotificationSourceContributor
{
    /// <summary>To the coordinators, when someone in the role changed what everyone reads about it.</summary>
    public static readonly NotificationSourceDefinition RoleDescriptionChanged = new("RoleDescriptionChanged", MessageCategory.TeamUpdates);
}
