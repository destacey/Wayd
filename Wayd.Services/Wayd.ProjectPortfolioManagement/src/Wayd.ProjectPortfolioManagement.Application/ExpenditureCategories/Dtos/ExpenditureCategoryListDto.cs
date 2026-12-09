using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ExpenditureCategories.Dtos;

/// <summary>An expenditure category as a row in the category list.</summary>
public sealed record ExpenditureCategoryListDto : IMapFrom<ExpenditureCategory>
{
    /// <summary>The expenditure category's numeric id.</summary>
    public int Id { get; set; }

    /// <summary>
    /// The name of the expenditure category (e.g., "Opex", "Capex", "Hybrid", etc.).
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Tracks the lifecycle of the category (e.g., Proposed, Active, Archived).
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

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

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ExpenditureCategory, ExpenditureCategoryListDto>()
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State));
    }
}
