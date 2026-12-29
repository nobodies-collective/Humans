using JetBrains.Annotations;
using System.ComponentModel.DataAnnotations;

namespace Humans.Containers.Contracts;

[UsedImplicitly(ImplicitUseKindFlags.Assign, ImplicitUseTargetFlags.WithMembers)]
public class ContainerFormModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(256, ErrorMessage = "Validation_MaxLength")]
    [RegularExpression(@"[^<>$]*", ErrorMessage = "Validation_InvalidCharacters")]
    public string Name { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Validation_MaxLength")]
    public string? Description { get; set; }

    public List<IFormFile> Images { get; set; } = [];

    /// <summary>Ids of gallery images to delete; <see cref="Guid.Empty"/> is the legacy single image.</summary>
    public List<Guid> RemoveImageIds { get; set; } = [];

    public ContainerData ToContainerData(Guid? campId) => new(
        CampId: campId,
        Name: Name,
        Description: Description,
        NewImages: [.. Images
            .Where(f => f.Length > 0)
            .Select(f => new ContainerImageUpload(f.OpenReadStream(), f.ContentType, f.FileName, f.Length))],
        RemoveImageIds: RemoveImageIds);
}

/// <summary>Model of <c>_ContainerFormFields</c>.</summary>
/// <param name="Key">Tells the forms on one page apart: the container's id, or its new owner's on an add form.</param>
/// <param name="Container">Null on an add form.</param>
/// <param name="Refused">What was sent, when this form's save was just refused; its errors are in ModelState.</param>
public sealed record ContainerFormFields(Guid Key, ContainerDto? Container, ContainerFormModel? Refused);
