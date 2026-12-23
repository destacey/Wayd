using CsvHelper;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Imports;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Extensions;

namespace Wayd.Web.Api.Models.BusinessOrganizations;

/// <summary>A single CSV row for the business organization import: one organization to create, and its first parent.</summary>
[CsvRecord]
public sealed partial class ImportBusinessOrganizationRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The organization's short code: 2 to 10 letters and digits, unique among business organizations, ended ones included.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the organization is called. At most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the organization is for. At most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The name of an active level label, such as Division; blank for none.</summary>
    public string? LevelLabel { get; set; }

    /// <summary>
    /// The code of the organization it sits beneath, anywhere in the file or already in Wayd; blank for directly beneath
    /// the top of the tree.
    /// </summary>
    public string? ParentCode { get; set; }

    /// <summary>The first day it is in the tree, past or future. Its parent must be in the tree by then.</summary>
    public DateOnly StartsOn { get; set; }

    /// <summary>The last day it is in the tree, on or after <c>StartsOn</c>; blank when no end is known.</summary>
    public DateOnly? EndsOn { get; set; }

    public ImportBusinessOrganizationDto ToImportBusinessOrganizationDto() =>
        new(Code.Trim(), Name.Trim(), Text(Description), Text(LevelLabel), Text(ParentCode), StartsOn.ToLocalDate(), EndsOn?.ToLocalDate());

    /// <summary>A cell's text, or null for a blank one.</summary>
    internal static string? Text(string? cell) => string.IsNullOrWhiteSpace(cell) ? null : cell.Trim();
}

public sealed class ImportBusinessOrganizationRequestValidator : CustomValidator<ImportBusinessOrganizationRequest>
{
    public ImportBusinessOrganizationRequestValidator()
    {
        RuleFor(o => o.Code).Must(code => BusinessOrganizationCode.IsValid(code?.Trim()))
            .WithMessage("The code must be 2 to 10 letters and digits.");
        RuleFor(o => o.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(o => o.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
        RuleFor(o => o.LevelLabel).MaximumLength(BusinessOrganizationLevelLabel.NameMaxLength);
        RuleFor(o => o.ParentCode).Must(code => BusinessOrganizationCode.IsValid(code?.Trim()))
            .When(o => ImportBusinessOrganizationRequest.Text(o.ParentCode) is not null)
            .WithMessage("The parent code must be 2 to 10 letters and digits.");
        RuleFor(o => o.StartsOn).NotEmpty();
        RuleFor(o => o.EndsOn)
            .Must((o, end) => end is null || o.StartsOn <= end)
            .WithMessage("The end date must be on or after the start date.");
    }
}
