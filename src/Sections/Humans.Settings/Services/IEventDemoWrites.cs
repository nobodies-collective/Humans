using Humans.Base.Attributes;
using Humans.Base.Interfaces;
using Humans.Settings.Contracts;

namespace Humans.Settings.Services;

/// <summary>
/// The write the demo story makes for the admin who started it. Takes the actor and checks no permission: only code
/// inside Settings that has already decided who acts may call it.
/// </summary>
[InternalContract]
internal interface IEventDemoWrites : IApplicationService
{
    /// <summary>Refused and audited exactly as an admin's own save.</summary>
    Task<EventSettingsSaveResult> SaveEventSettingsAsync(
        EventSettingsInfo settings, Guid actorUserId, CancellationToken cancellationToken = default);
}
