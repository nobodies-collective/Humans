using Humans.Audit.Contracts;

namespace Humans.Rideshare;

/// <summary>The audit actions Rideshare writes. Names are stored on audit rows: never rename one.</summary>
internal sealed class RideshareAuditActions : AuditActionContributor
{
    public static readonly AuditActionDefinition RideshareSettingsUpdated = new("RideshareSettingsUpdated", AuditKept.Forever);

    // Written by the rideshare.event-ids handover, one per trip, request or settings row it files.
    public static readonly AuditActionDefinition RideshareEventStamped = new("RideshareEventStamped", AuditKept.Forever);
}
