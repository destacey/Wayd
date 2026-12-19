using Wayd.Common.Application.Employees.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

/// <summary>
/// The full frozen snapshot of a recorded project score, including every criterion rating and computed
/// output value as they were at scoring time.
/// </summary>
public sealed record ProjectScoreDetailsDto : IMapFrom<ProjectScore>
{
    /// <summary>The recorded score's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The id of the project the score belongs to.</summary>
    public Guid ProjectId { get; set; }
    /// <summary>The score's position in the project's score history, increasing with each score; the highest is the project's current score.</summary>
    public long Sequence { get; set; }
    /// <summary>The id of the scoring model version used. The version may since have been superseded or its model archived; the score keeps what it was scored against.</summary>
    public Guid ScoringModelId { get; set; }
    /// <summary>The scoring model's numeric key, as it was at scoring time.</summary>
    public int ScoringModelKey { get; set; }
    /// <summary>The scoring model's name, as it was at scoring time.</summary>
    public required string ScoringModelName { get; set; }
    /// <summary>The number of the scoring model version used, from 1.</summary>
    public int ScoringModelVersion { get; set; }
    /// <summary>The value of the model's primary output: the project's headline score.</summary>
    public decimal PrimaryValue { get; set; }
    /// <summary>When the score was recorded.</summary>
    public Instant ScoredOn { get; set; }
    /// <summary>The employee who recorded the score. Null when that employee cannot be found.</summary>
    public EmployeeNavigationDto? ScoredBy { get; set; }
    /// <summary>The criterion ratings that produced the score, in the model's display order.</summary>
    public required List<ProjectScoreRatingDto> Ratings { get; set; }
    /// <summary>Every output the model computed, in evaluation order.</summary>
    public required List<ProjectScoreOutputDto> Outputs { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectScore, ProjectScoreDetailsDto>()
            .Map(dest => dest.ScoredBy, src => src.ScoredBy != null ? EmployeeNavigationDto.From(src.ScoredBy) : null)
            .Map(dest => dest.Ratings, src => src.Ratings.OrderBy(r => r.Order))
            .Map(dest => dest.Outputs, src => src.Outputs.OrderBy(o => o.Order));
    }
}
