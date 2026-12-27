using Humans.Base.Interfaces;
using Microsoft.Extensions.Options;
using Humans.Base.Configuration;

namespace Humans.DemoData.Host;

/// <summary>The handbook, read from this checkout instead of GitHub.</summary>
internal sealed class CheckoutGuide(IOptions<GuideSettings> settings) : IGuideContentSource
{
    private static readonly string Root = Checkout.Root;

    public Task<string> GetMarkdownAsync(string fileStem, CancellationToken cancellationToken = default) =>
        GetMarkdownAsync(settings.Value.FolderPath, fileStem, cancellationToken);

    public Task<string> GetMarkdownAsync(string folderPath, string fileStem, CancellationToken cancellationToken = default) =>
        File.ReadAllTextAsync(Path.Combine(Root, folderPath, fileStem + ".md"), cancellationToken);

    public Task<(IReadOnlyList<string> Paths, bool IsComplete)> ListMarkdownPathsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> paths = [.. new[] { "docs", "src", "memory" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Root, folder), "*.md", SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Contains("/bin/", StringComparison.Ordinal) && !path.Contains("/obj/", StringComparison.Ordinal))];
        return Task.FromResult((paths, true));
    }

    public Task<IReadOnlyList<string>> ListMarkdownStemsAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(Root, folderPath);
        return Task.FromResult<IReadOnlyList<string>>(Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*.md").Select(path => Path.GetFileNameWithoutExtension(path))]
            : []);
    }
}
