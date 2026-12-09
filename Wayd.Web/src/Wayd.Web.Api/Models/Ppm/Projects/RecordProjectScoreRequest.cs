using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Commands;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Records a new score for a project against its portfolio's scoring model. The score becomes the current one; earlier scores are kept in the project's history.</summary>
public sealed record RecordProjectScoreRequest
{
    /// <summary>One rating for every criterion of the portfolio's scoring model. Required; at least one entry.</summary>
    public required List<CriterionRatingRequest> Ratings { get; set; } = [];

    /// <summary>The rating given to one criterion of the scoring model.</summary>
    public sealed record CriterionRatingRequest
    {
        /// <summary>Id of the scoring model criterion being rated.</summary>
        public Guid CriterionId { get; set; }

        /// <summary>The numeric rating, for a criterion with no rating scale; leave null when the criterion is rated by <c>ratingLevelId</c>.</summary>
        public decimal? Value { get; set; }

        /// <summary>Id of the chosen level of the criterion's rating scale, for a criterion that has a scale; leave null for a criterion rated by <c>value</c>.</summary>
        public Guid? RatingLevelId { get; set; }
    }

    public RecordProjectScoreCommand ToCommand(Guid projectId)
        => new(
            projectId,
            Ratings
                .Select(r => new RecordProjectScoreCommand.CriterionRatingInput(r.CriterionId, r.Value, r.RatingLevelId))
                .ToList());
}

public sealed class RecordProjectScoreRequestValidator : CustomValidator<RecordProjectScoreRequest>
{
    public RecordProjectScoreRequestValidator()
    {
        RuleFor(r => r.Ratings)
            .NotEmpty()
            .WithMessage("At least one criterion rating is required.");

        RuleForEach(r => r.Ratings).ChildRules(rating =>
        {
            rating.RuleFor(r => r.CriterionId).NotEmpty();
        });
    }
}
