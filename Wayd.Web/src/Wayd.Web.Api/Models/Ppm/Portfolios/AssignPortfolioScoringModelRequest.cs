namespace Wayd.Web.Api.Models.Ppm.Portfolios;

/// <summary>Assigns a scoring model to a portfolio, replacing any model already assigned, so its projects can be scored and ranked.</summary>
public sealed record AssignPortfolioScoringModelRequest
{
    /// <summary>Id of the scoring model to assign; it must be Active.</summary>
    public Guid ScoringModelId { get; set; }
}

public sealed class AssignPortfolioScoringModelRequestValidator : CustomValidator<AssignPortfolioScoringModelRequest>
{
    public AssignPortfolioScoringModelRequestValidator()
    {
        RuleFor(r => r.ScoringModelId).NotEmpty();
    }
}
