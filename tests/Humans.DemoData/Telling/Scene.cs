using NodaTime;

namespace Humans.DemoData.Telling;

/// <summary>
/// Something that happens on one <paramref name="Day"/> of the story, counted from the gate opening: negative is before.
/// </summary>
internal sealed record Scene(int Day, string Name, Func<World, Task> PlayAsync)
{
    public LocalTime Time { get; init; } = new(10, 0);
}
