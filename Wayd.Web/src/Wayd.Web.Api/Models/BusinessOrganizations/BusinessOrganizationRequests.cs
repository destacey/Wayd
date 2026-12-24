using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Web.Api.Models.BusinessOrganizations;

/// <summary>Creates a business organization beneath a parent from a day.</summary>
public sealed record CreateBusinessOrganizationRequest
{
    /// <summary>What the organization is called. Required; at most 128 characters.</summary>
    public string Name { get; set; } = null!;

    /// <summary>Its short code: 2 to 10 letters and digits, stored in upper case, unique among business organizations.</summary>
    public string Code { get; set; } = null!;

    /// <summary>What it is for; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The id of an active level label, such as Division, or null for none.</summary>
    public Guid? LevelLabelId { get; set; }

    /// <summary>The id of the organization it sits beneath.</summary>
    public Guid ParentId { get; set; }

    /// <summary>The first day it is in the tree, as `YYYY-MM-DD`, past or future.</summary>
    public LocalDate StartsOn { get; set; }

    public CreateBusinessOrganizationCommand ToCreateBusinessOrganizationCommand() =>
        new(Name, Code, Description, LevelLabelId, ParentId, StartsOn);
}

public sealed class CreateBusinessOrganizationRequestValidator : CustomValidator<CreateBusinessOrganizationRequest>
{
    public CreateBusinessOrganizationRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(r => r.Code).ValidBusinessOrganizationCode();
        RuleFor(r => r.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
        RuleFor(r => r.ParentId).NotEmpty();
        RuleFor(r => r.StartsOn).NotEmpty();
    }
}

/// <summary>Replaces a business organization's descriptive fields. A field left out is cleared.</summary>
public sealed record UpdateBusinessOrganizationRequest
{
    /// <summary>What the organization is called. Required; at most 128 characters.</summary>
    public string Name { get; set; } = null!;

    /// <summary>Its short code: 2 to 10 letters and digits, stored in upper case, unique among business organizations.</summary>
    public string Code { get; set; } = null!;

    /// <summary>What it is for; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The id of an active level label, or of the one it already has; null for none.</summary>
    public Guid? LevelLabelId { get; set; }

    public UpdateBusinessOrganizationCommand ToUpdateBusinessOrganizationCommand(Guid id) =>
        new(id, Name, Code, Description, LevelLabelId);
}

public sealed class UpdateBusinessOrganizationRequestValidator : CustomValidator<UpdateBusinessOrganizationRequest>
{
    public UpdateBusinessOrganizationRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(r => r.Code).ValidBusinessOrganizationCode();
        RuleFor(r => r.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
    }
}

/// <summary>Moves a business organization beneath another parent from a day.</summary>
public sealed record MoveBusinessOrganizationRequest
{
    /// <summary>The id of the new parent.</summary>
    public Guid ParentId { get; set; }

    /// <summary>The first day beneath the new parent, as `YYYY-MM-DD`, past or future.</summary>
    public LocalDate EffectiveOn { get; set; }
}

public sealed class MoveBusinessOrganizationRequestValidator : CustomValidator<MoveBusinessOrganizationRequest>
{
    public MoveBusinessOrganizationRequestValidator()
    {
        RuleFor(r => r.ParentId).NotEmpty();
        RuleFor(r => r.EffectiveOn).NotEmpty();
    }
}

/// <summary>What a mistaken parent period should have said.</summary>
public sealed record CorrectBusinessOrganizationParentPeriodRequest
{
    /// <summary>The id of the parent the period should name.</summary>
    public Guid ParentId { get; set; }

    /// <summary>The day the period should start, as `YYYY-MM-DD`.</summary>
    public LocalDate Start { get; set; }
}

public sealed class CorrectBusinessOrganizationParentPeriodRequestValidator : CustomValidator<CorrectBusinessOrganizationParentPeriodRequest>
{
    public CorrectBusinessOrganizationParentPeriodRequestValidator()
    {
        RuleFor(r => r.ParentId).NotEmpty();
        RuleFor(r => r.Start).NotEmpty();
    }
}

/// <summary>Ends a business organization, or corrects the day it ends.</summary>
public sealed record EndBusinessOrganizationRequest
{
    /// <summary>The last day it is in the tree, as `YYYY-MM-DD`, past or future.</summary>
    public LocalDate LastDay { get; set; }

    /// <summary>
    /// The id of the organization that owns, from the next day, every record this one would have. Required when it owns any
    /// after its last day.
    /// </summary>
    public Guid? SuccessorId { get; set; }
}

public sealed class EndBusinessOrganizationRequestValidator : CustomValidator<EndBusinessOrganizationRequest>
{
    public EndBusinessOrganizationRequestValidator()
    {
        RuleFor(r => r.LastDay).NotEmpty();
        RuleFor(r => r.SuccessorId).NotEqual(Guid.Empty);
    }
}

/// <summary>A level label's name and description.</summary>
public sealed record BusinessOrganizationLevelLabelRequest
{
    /// <summary>What the label is called, such as Division; unique, ignoring case. Required; at most 64 characters.</summary>
    public string Name { get; set; } = null!;

    /// <summary>What it is for; at most 512 characters.</summary>
    public string? Description { get; set; }
}

public sealed class BusinessOrganizationLevelLabelRequestValidator : CustomValidator<BusinessOrganizationLevelLabelRequest>
{
    public BusinessOrganizationLevelLabelRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(BusinessOrganizationLevelLabel.NameMaxLength);
        RuleFor(r => r.Description).MaximumLength(BusinessOrganizationLevelLabel.DescriptionMaxLength);
    }
}

/// <summary>The level labels in their new order.</summary>
public sealed record ReorderBusinessOrganizationLevelLabelsRequest
{
    /// <summary>Every label's id, active and inactive, each once, in the new order.</summary>
    public List<Guid> LabelIds { get; set; } = [];
}
