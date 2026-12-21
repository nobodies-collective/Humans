using Humans.Audit.Contracts;

namespace Humans.Rideshare;

/// <summary>The audit actions Rideshare writes. Names are stored on audit rows: never rename one.</summary>
internal sealed class RideshareAuditActions : AuditActionContributor
{
    public static readonly AuditActionDefinition RideshareSettingsUpdated = new("RideshareSettingsUpdated", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareOfferCreated = new("RideshareOfferCreated", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareOfferCancelled = new("RideshareOfferCancelled", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareRequestCreated = new("RideshareRequestCreated", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareRequestCancelled = new("RideshareRequestCancelled", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareInterestCreated = new("RideshareInterestCreated", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareInterestAccepted = new("RideshareInterestAccepted", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareInterestDeclined = new("RideshareInterestDeclined", AuditKept.Forever);
    public static readonly AuditActionDefinition RideshareInterestWithdrawn = new("RideshareInterestWithdrawn", AuditKept.Forever);
}
