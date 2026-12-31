using Humans.Cantina.Domain;
using System.Globalization;
using Humans.Base.Csv;
using Humans.Base.Extensions;
using Humans.Cantina.Services.Dtos;

namespace Humans.Cantina.Models;

/// <summary>Column order mirrors the on-screen matrix in <c>Views/Cantina/Day.cshtml</c>.</summary>
internal static class CantinaDailyMatrixCsvWriter
{
    public static byte[] Write(DailyMatrixDto dto)
    {
        return HumansCsv.WriteBytes(csv =>
        {
            csv.WriteRow(string.Format(CultureInfo.InvariantCulture, "Cantina — {0}", dto.CalendarDate.ToInvariantDate() ?? "(no active event)"));
            csv.WriteRow(string.Format(CultureInfo.InvariantCulture, "Total on site: {0}", dto.TotalOnSite));
            csv.WriteRow(string.Format(CultureInfo.InvariantCulture, "Unanswered: {0}", dto.UnansweredCount));
            csv.WriteBlankLine();

            // "Other" gets its own flag and free-text columns instead.
            var diet = DietaryOptions.DietaryPreferences.Where(d => !string.Equals(d, DietaryOptions.OtherOption, StringComparison.Ordinal)).ToList();
            var allergyChips = DietaryOptions.AllergyOptions.Where(a => !string.Equals(a, DietaryOptions.OtherOption, StringComparison.Ordinal)).ToList();
            var intoleranceChips = DietaryOptions.IntoleranceOptions.Where(i => !string.Equals(i, DietaryOptions.OtherOption, StringComparison.Ordinal)).ToList();

            var cols = new List<string>(capacity: 1 + diet.Count + 2 + allergyChips.Count + 2 + intoleranceChips.Count + 2)
            {
                "Burner",
            };
            cols.AddRange(diet);
            cols.Add("Other diet");
            cols.Add("Other diet text");
            cols.AddRange(allergyChips);
            cols.Add("Other allergy");
            cols.Add("Other allergy text");
            cols.AddRange(intoleranceChips);
            cols.Add("Other intolerance");
            cols.Add("Other intolerance text");
            csv.WriteRow([.. cols]);

            foreach (var p in dto.People)
            {
                var row = new List<string>(cols.Count) { p.BurnerName };
                AddSelections(row, diet,
                    option => string.Equals(p.DietaryPreference, option, StringComparison.Ordinal), p.DietaryPreferenceOtherText);
                AddSelections(row, allergyChips, option => p.Allergies.Contains(option), p.AllergyOtherText);
                AddSelections(row, intoleranceChips, option => p.Intolerances.Contains(option), p.IntoleranceOtherText);
                csv.WriteRow([.. row]);
            }

            if (dto.People.Count > 0)
            {
                var totals = new List<object>(cols.Count) { "TOTALS" };
                AddTotals(totals, diet, dto.CountDietaryPreference);
                AddTotals(totals, allergyChips, dto.CountAllergy);
                AddTotals(totals, intoleranceChips, dto.CountIntolerance);
                csv.WriteRow([.. totals]);
            }
        });
    }

    private static void AddSelections(List<string> row, IEnumerable<string> options, Func<string, bool> selected, string? otherText)
    {
        foreach (var option in options.Append(DietaryOptions.OtherOption))
            row.Add(selected(option) ? "x" : string.Empty);
        row.Add(otherText ?? string.Empty);
    }

    private static void AddTotals(List<object> row, IEnumerable<string> options, Func<string, int> count)
    {
        foreach (var option in options.Append(DietaryOptions.OtherOption))
            row.Add(count(option));
        row.Add("—"); // Free text has no total.
    }
}
