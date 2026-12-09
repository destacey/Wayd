using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Portfolios.Dtos;

/// <summary>A project portfolio as a picker option: just its id and name.</summary>
public sealed record ProjectPortfolioOptionDto : IMapFrom<ProjectPortfolio>
{
    /// <summary>The portfolio's id.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the portfolio.
    /// </summary>
    public required string Name { get; set; }
}
