namespace Humans.Events.Services;

/// <summary>Whether Events is open now, from memory: menus and the page filter ask without awaiting.</summary>
internal interface IEventsSwitch
{
    bool IsOpen();
}
