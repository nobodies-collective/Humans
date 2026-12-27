using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Humans.DemoData.Host;

/// <summary>Numbers that look like a vendor's own and are the same on every run.</summary>
internal static class VendorIds
{
    /// <summary>24 characters, the <paramref name="number"/>th one <paramref name="vendor"/> gives out.</summary>
    public static string Of(string vendor, int number) => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{vendor} {number}"))))[..24];
}
