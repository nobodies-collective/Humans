using System.Security.Cryptography;
using System.Text;

namespace Humans.DemoData.Host;

internal static class Checkout
{
    /// <summary>The repository folder this was built from.</summary>
    public static string Root { get; } = Find();

    /// <summary>Tells checkouts on one machine apart, so each keeps its own demo database.</summary>
    public static string Id { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Root)))[..8];

    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Humans.slnx")))
                return folder.FullName;
        }

        throw new InvalidOperationException("Run the demo from a checkout of Humans.");
    }
}
