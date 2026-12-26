namespace Humans.DemoData.Telling;

/// <summary>
/// A moment to start the app from. The story is the same for all of them; each stops on another day,
/// <paramref name="Today"/>, counted from the gate opening. An empty one has only the first admin.
/// </summary>
internal sealed record StartingCase(string Name, string Shows, int Today, bool IsEmpty = false)
{
    public static readonly StartingCase Signup = new("signup", "Ten weeks before the event, with signups open", -70);

    public static readonly IReadOnlyList<StartingCase> All =
    [
        new("empty", "A new install with one admin and nothing else", -70, IsEmpty: true),
        Signup,
    ];
}
