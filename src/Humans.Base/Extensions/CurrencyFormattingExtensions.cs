using System.Globalization;

namespace Humans.Base.Extensions;

/// <summary>
/// The one sanctioned home for money formatting. Every amount in Humans is in euros, so a figure is written bare
/// ("1.234,56"): no €, no "EUR", in the cell, the header or the label. Grouping/decimal separators follow the request
/// UI language; form parsing keeps its own culture.
/// </summary>
public static class CurrencyFormattingExtensions
{
    /// <summary>Euro amount as a bare figure (e.g. "1.234,56"). <paramref name="decimals"/> defaults to 2; pass 0 for whole-euro displays.</summary>
    /// <param name="value">The amount, in euros.</param>
    /// <param name="decimals">Decimals shown.</param>
    /// <param name="symbol">Adds a trailing " €". Only for a price a ticket buyer is asked to pay and an email to a
    /// member or buyer: both are read outside the app, where nothing says the figure is in euros.</param>
    public static string ToEuro(this decimal value, int decimals = 2, bool symbol = false) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentUICulture) + (symbol ? " €" : "");

    /// <summary>Euro amount for a nullable value; null renders as the empty string.</summary>
    public static string ToEuro(this decimal? value, int decimals = 2, bool symbol = false) =>
        value.HasValue ? value.Value.ToEuro(decimals, symbol) : string.Empty;

    /// <summary>Euro amount with an explicit leading sign: "+1.234,56" / "-62.000,00". For
    /// pages that read in a point-of-view convention (money in vs. money out) rather than
    /// Holded's raw debit/credit sides.</summary>
    public static string ToSignedEuro(this decimal value, int decimals = 2) =>
        (value >= 0 ? "+" : "") + value.ToEuro(decimals);
}
