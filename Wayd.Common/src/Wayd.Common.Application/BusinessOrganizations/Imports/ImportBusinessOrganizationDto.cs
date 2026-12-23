using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Imports;

/// <summary>One business organization to create, with its first parent. Everything it refers to is named, not given by id.</summary>
/// <param name="Code">Its short code, unique among business organizations.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Description">What it is for.</param>
/// <param name="LevelLabel">The name of the active level label it has, or null for none.</param>
/// <param name="ParentCode">The code of the organization it sits beneath, in the file or already in Wayd; null for the top of the tree.</param>
/// <param name="StartsOn">The first day it is in the tree.</param>
/// <param name="EndsOn">The last day it is in the tree, or null when no end is known.</param>
public sealed record ImportBusinessOrganizationDto(
    string Code, string Name, string? Description, string? LevelLabel, string? ParentCode, LocalDate StartsOn, LocalDate? EndsOn);

public sealed class ImportBusinessOrganizationDtoValidator : CustomValidator<ImportBusinessOrganizationDto>
{
    public ImportBusinessOrganizationDtoValidator()
    {
        RuleFor(o => o.Code).ValidBusinessOrganizationCode();
        RuleFor(o => o.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(o => o.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
        RuleFor(o => o.LevelLabel).MaximumLength(BusinessOrganizationLevelLabel.NameMaxLength);
        RuleFor(o => o.ParentCode!).ValidBusinessOrganizationCode().When(o => o.ParentCode is not null);
        RuleFor(o => o.StartsOn).NotEmpty();
        RuleFor(o => o.EndsOn)
            .Must((o, end) => end is null || o.StartsOn <= end)
            .WithMessage("The end date must be on or after the start date.");
    }
}
