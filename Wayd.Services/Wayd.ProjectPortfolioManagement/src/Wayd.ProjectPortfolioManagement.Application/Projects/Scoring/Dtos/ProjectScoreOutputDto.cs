using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

/// <summary>One computed output of a recorded project score, frozen as it was at scoring time.</summary>
public sealed record ProjectScoreOutputDto : IMapFrom<ProjectScoreOutput>
{
    /// <summary>The output's formula token: the identifier the model's formulas use for it.</summary>
    public required string Token { get; set; }
    /// <summary>The output's display name.</summary>
    public required string Name { get; set; }
    /// <summary>The computed value of the output.</summary>
    public decimal Value { get; set; }
    /// <summary>Whether this output was the model's primary score at scoring time.</summary>
    public bool IsPrimary { get; set; }
    /// <summary>The output's evaluation order within the model.</summary>
    public int Order { get; set; }
}
