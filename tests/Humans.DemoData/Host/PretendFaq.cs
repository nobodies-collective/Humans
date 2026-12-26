using Humans.Base.Interfaces;

namespace Humans.DemoData.Host;

/// <summary>The questions people answer for each other, which the real app reads from a repository of their own.</summary>
internal sealed class PretendFaq : IGuideContentSource
{
    private static readonly Dictionary<string, string> Topics = new(StringComparer.Ordinal)
    {
        ["barrios"] = "# What is a barrio?\n\n## Overview\nPeople who camp and cook together.\n\n## Keywords\nbarrio camp group join\n\nWrite to whoever runs it before you arrive. Most are full a month before the gate opens.",
        ["dogs"] = "# Can I bring my dog?\n\n## Overview\nOnly assistance dogs.\n\n## Keywords\ndog pet animal\n\nIt is too hot, too loud and there is too much broken glass from other people's art.",
        ["leave-no-trace"] = "# What does leave no trace mean?\n\n## Overview\nEverything you bring goes home with you.\n\n## Keywords\ntrash rubbish glitter bins\n\nThere are no bins. Bring a bag, and one for whoever forgot theirs.",
        ["power"] = "# Can I plug something in?\n\n## Overview\nAsk the Power team before you come, in watts.\n\n## Keywords\nelectricity lights generator plug\n\nSolar and a battery is easier than a cable across the field.",
        ["water"] = "# Is there water?\n\n## Overview\nThere are taps on the main paths.\n\n## Keywords\nwater drink tap shower\n\nBring containers. Five litres a day for each person, more if you cook.",
    };

    public Task<string> GetMarkdownAsync(string fileStem, CancellationToken cancellationToken = default) =>
        Topics.TryGetValue(fileStem, out var body) ? Task.FromResult(body) : throw new FileNotFoundException($"Nobody wrote about {fileStem}.");

    public Task<string> GetMarkdownAsync(string folderPath, string fileStem, CancellationToken cancellationToken = default) =>
        GetMarkdownAsync(fileStem, cancellationToken);

    public Task<(IReadOnlyList<string> Paths, bool IsComplete)> ListMarkdownPathsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<(IReadOnlyList<string>, bool)>(([.. Topics.Keys.Select(topic => $"{topic}.md")], true));

    public Task<IReadOnlyList<string>> ListMarkdownStemsAsync(string folderPath, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([.. Topics.Keys]);
}
