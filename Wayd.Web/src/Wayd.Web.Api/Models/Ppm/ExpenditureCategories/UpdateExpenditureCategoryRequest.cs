using Wayd.ProjectPortfolioManagement.Application.ExpenditureCategories.Commands;

namespace Wayd.Web.Api.Models.Ppm.ExpenditureCategories;

/// <summary>Replaces an expenditure category's details; every field is overwritten, so an omitted accounting code is cleared and an omitted flag becomes false. Once the category is Active, <c>isCapitalizable</c> and <c>requiresDepreciation</c> must be sent unchanged; an Archived category cannot be updated.</summary>
public sealed record UpdateExpenditureCategoryRequest
{
    /// <summary>The expenditure category's id; must match the id in the route.</summary>
    public int Id { get; set; }

    /// <summary>
    /// The name of the expenditure category (e.g., "Opex", "Capex", "Hybrid", etc.).
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// Detailed description of what qualifies under this expenditure category.
    /// </summary>
    public string Description { get; set; } = default!;

    /// <summary>
    /// Defines whether the expenditure is treated as capitalizable.
    /// </summary>
    public bool IsCapitalizable { get; set; }

    /// <summary>
    /// Defines whether the expenditure requires asset depreciation tracking.
    /// </summary>
    public bool RequiresDepreciation { get; set; }

    /// <summary>
    /// Reporting codes or financial classifications for the expenditure category.
    /// </summary>
    public string? AccountingCode { get; set; }

    public UpdateExpenditureCategoryCommand ToUpdateExpenditureCategoryCommand()
    {
        return new UpdateExpenditureCategoryCommand(Id, Name, Description, IsCapitalizable, RequiresDepreciation, AccountingCode);
    }
}

public sealed class UpdateExpenditureCategoryRequestValidator : AbstractValidator<UpdateExpenditureCategoryRequest>
{
    public UpdateExpenditureCategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(1024);

        RuleFor(x => x.AccountingCode)
            .MaximumLength(64);
    }
}