using Humans.Store.Services.Dtos;

namespace Humans.Store.Models;

/// <summary>One account dropdown. A <paramref name="Selected"/> account missing from <paramref name="Choices"/> still
/// shows, flagged, so the gap is visible; saving it is refused. In a table the column heading is the visible label, so
/// <paramref name="ShowLabel"/> stays off and the label is only read out.</summary>
internal sealed record AccountPickerModel(
    string Name, string Id, string Label, int? Selected, IReadOnlyList<AccountChoice> Choices, bool ShowLabel = false);
