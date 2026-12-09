using Wayd.ProjectPortfolioManagement.Application.ExpenditureCategories.Commands;

namespace Wayd.Web.Api.Models.Ppm.ExpenditureCategories;

/// <summary>Creates an expenditure category in the Proposed state; it must be activated before a project can use it.</summary>
public sealed record CreateExpenditureCategoryRequest
{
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

    public CreateExpenditureCategoryCommand ToCreateExpenditureCategoryCommand()
    {
        return new CreateExpenditureCategoryCommand(Name, Description, IsCapitalizable, RequiresDepreciation, AccountingCode);
    }
}

public sealed class CreateExpenditureCategoryRequestValidator : AbstractValidator<CreateExpenditureCategoryRequest>
{
    public CreateExpenditureCategoryRequestValidator()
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