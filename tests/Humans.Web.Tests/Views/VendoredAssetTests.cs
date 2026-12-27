using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Helpers;

namespace Humans.Web.Tests.Views;

/// <summary>
/// <c>wwwroot/lib/&lt;name&gt;/&lt;version&gt;/</c> is served with a one-year immutable cache, so changed files need a
/// new folder (and so a new URL). <see cref="FrontEndLibraries"/> names the version; references leave it out.
/// </summary>
public partial class VendoredAssetTests
{
    private static readonly Dictionary<string, string> Fingerprints = new(StringComparer.Ordinal)
    {
        ["aspnet-client-validation"] = "005226a407752305",
        ["bootstrap"] = "db2a9ea8718c6c78",
        ["chart.js"] = "137c0f576e4023f5",
        ["dompurify"] = "d51cf1473e14673c",
        ["easymde"] = "4bfb02e44feb1341",
        ["flag-icons"] = "788012e3682c70e2",
        ["flatpickr"] = "69f16a5016de4232",
        ["font-awesome"] = "02dba2078a0c374a",
        ["google-fonts"] = "1f32d83520f6c6a6",
        ["mapbox-gl-draw"] = "2bb8e3a781f051cb",
        ["maplibre-gl"] = "ec0be4357c28d791",
        ["marked"] = "6c02190adf0d72df",
        ["markerclusterer"] = "7b4c7f6de812b442",
        ["signalr"] = "c151f9815b654d25",
        ["tom-select"] = "abc01a0074c64d56",
        ["turf"] = "edab6367742dbb0b",
        ["zxing-browser"] = "913d76a2e237e55b",
    };

    // "~/lib/…", "/lib/…" or "../lib/…" opening a string or url().
    [GeneratedRegex("""["'(](?:~|\.\.)?/lib/(?<path>[^"'()?#\s]+)""", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex LibReference();

    [HumansFact]
    public void VersionFolder_Content_MatchesFingerprint()
    {
        var lib = Path.Combine(SrcRoot(), "Humans.Web", "wwwroot", "lib");

        var actual = Directory.EnumerateFiles(lib, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(lib, f).Replace('\\', '/'))
            .GroupBy(f => string.Join('/', f.Split('/').Take(2)), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => Fingerprint(lib, g), StringComparer.Ordinal);
        actual.Keys.Should().BeEquivalentTo(FrontEndLibraries.Versions.Select(v => $"{v.Key}/{v.Value}"));

        actual.ToDictionary(a => a.Key.Split('/')[0], a => a.Value, StringComparer.Ordinal).Should().BeEquivalentTo(Fingerprints,
            "browsers keep /lib/ files for a year: put changed files in a new version folder, list it in FrontEndLibraries and record it here");
    }

    [HumansFact]
    public void LibReference_Target_Exists()
    {
        var src = SrcRoot();
        var lib = Path.Combine(src, "Humans.Web", "wwwroot", "lib");

        var references = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
            .Select(f => f.Replace('\\', '/'))
            .Where(f => !f.Contains("/bin/", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal)
                && !f.Contains("/wwwroot/lib/", StringComparison.Ordinal)
                && (f.EndsWith(".cshtml", StringComparison.Ordinal) || f.EndsWith(".css", StringComparison.Ordinal)
                    || f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal)))
            .SelectMany(f => LibReference().Matches(File.ReadAllText(f)).Select(m => (File: f, Path: m.Groups["path"].Value)))
            .ToList();

        references.Should().NotBeEmpty();
        references.Where(r => !Exists(r.Path)).Should().BeEmpty("a reference names a listed library's file, without the version");

        bool Exists(string path)
        {
            var parts = path.Split('/', 2);
            return parts.Length == 2 && FrontEndLibraries.Versions.TryGetValue(parts[0], out var version)
                && File.Exists(Path.Combine(lib, parts[0], version, parts[1]));
        }
    }

    private static string Fingerprint(string lib, IEnumerable<string> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(file + "\0"));
            hash.AppendData(SHA256.HashData(File.ReadAllBytes(Path.Combine(lib, file))));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    private static string SrcRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Humans.slnx")))
            dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? AppContext.BaseDirectory, "src");
    }
}
