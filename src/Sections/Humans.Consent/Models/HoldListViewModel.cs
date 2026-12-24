using System.ComponentModel.DataAnnotations;
using Humans.Consent.Domain;
using Humans.Consent.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Humans.Consent.Models;

internal sealed class HoldListViewModel
{
    [Required(ErrorMessage = "Enter a name.")]
    [StringLength(HoldName.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    [StringLength(HoldName.MaxNoteLength)]
    public string? Note { get; set; }

    [BindNever]
    public IReadOnlyList<HoldListEntry> Entries { get; set; } = [];
}
