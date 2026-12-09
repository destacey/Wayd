using Wayd.Common.Extensions;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ExpenditureCategories.Dtos;

/// <summary>An expenditure category as a picker option. Only Active categories are listed unless archived ones are requested.</summary>
public sealed record ExpenditureCategoryOptionDto : IMapFrom<ExpenditureCategory>
{
    /// <summary>The expenditure category's numeric id.</summary>
    public int Id { get; set; }

    /// <summary>
    /// The name of the expenditure category (e.g., "Opex", "Capex", "Hybrid", etc.).
    /// </summary>
    public required string Name { get; set; }

    /// <summary>The category's lifecycle state as its display name: "Active" or "Archived".</summary>
    public required string State { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ExpenditureCategory, ExpenditureCategoryOptionDto>()
            .Map(dest => dest.State, src => src.State.GetDisplayName());
    }
}
