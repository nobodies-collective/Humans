namespace Humans.Events.Services;

/// <summary>Whether Events is open now, from memory: menus ask without awaiting.</summary>
internal interface IEventsSwitch
{
    bool IsOpen();

    /// <summary>The same, loading the window first when the start-up load failed.</summary>
    Task<bool> IsOpenAsync(CancellationToken ct = default);
}
