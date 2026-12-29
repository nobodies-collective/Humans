namespace Humans.Camps.Models;

internal sealed class CampRoleDefinitionListViewModel
{
    public required IReadOnlyList<CampRoleDefinitionListRowViewModel> Active { get; init; }
    public required IReadOnlyList<CampRoleDefinitionListRowViewModel> Deactivated { get; init; }
}

internal sealed record CampRoleDefinitionListRowViewModel(
    Guid Id, string Name, string Slug, string? Description, string Slots, int MinimumRequired,
    int SortOrder, string? GroupEmail);
