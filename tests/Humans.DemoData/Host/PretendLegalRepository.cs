using System.Security.Cryptography;
using System.Text;
using Humans.Consent.Services;

namespace Humans.DemoData.Host;

/// <summary>
/// Stands in for the GitHub repository the legal documents are published from. The story puts a text in a folder; the
/// app's own sync then fetches it, exactly as it does after a commit.
/// </summary>
internal sealed class PretendLegalRepository : IGitHubLegalDocumentConnector
{
    private readonly Dictionary<string, (string Text, string Commit)> _files = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _commits = new(StringComparer.Ordinal);

    /// <summary>Puts a document in <paramref name="folder"/>, in each language. Spanish is the one that counts.</summary>
    public void Commit(string folder, string message, IReadOnlyDictionary<string, string> texts)
    {
        var commit = Sha(folder + message);
        _commits[commit] = message;
        foreach (var (language, text) in texts)
        {
            var suffix = string.Equals(language, "es", StringComparison.Ordinal) ? "" : "-" + language;
            _files[$"{folder}/document{suffix}.md"] = (text, commit);
        }
    }

    public Task<IReadOnlyDictionary<string, string>> DiscoverLanguageFilesAsync(string folderPath, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(FilesIn(folderPath).ToDictionary(f => f.Language, f => f.Path, StringComparer.Ordinal));

    public Task<GitHubFileContent?> GetFileContentAsync(string path, CancellationToken ct = default) =>
        Task.FromResult(_files.TryGetValue(path, out var file) ? new GitHubFileContent(file.Text, Sha(file.Text), file.Commit) : null);

    public Task<string?> GetCommitMessageAsync(string sha, CancellationToken ct = default) =>
        Task.FromResult(_commits.GetValueOrDefault(sha));

    public Task<IReadOnlyDictionary<string, string>> GetFolderContentByPrefixAsync(
        string folderPath, string filePrefix, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(FilesIn(folderPath).ToDictionary(f => f.Language, f => _files[f.Path].Text, StringComparer.Ordinal));

    private IEnumerable<(string Language, string Path)> FilesIn(string folder) => _files.Keys
        .Where(path => path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal))
        .Select(path => (path.EndsWith("document.md", StringComparison.Ordinal) ? "es" : path[^5..^3], path));

    private static string Sha(string text) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(text)));
}
