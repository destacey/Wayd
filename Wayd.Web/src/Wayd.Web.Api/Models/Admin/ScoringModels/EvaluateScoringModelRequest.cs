using Wayd.Common.Application.Scoring.ScoringModels.Queries;

namespace Wayd.Web.Api.Models.Admin.ScoringModels;

/// <summary>
/// A request to evaluate (test) a scoring model against a set of supplied criterion values, returning
/// the resulting output values without persisting anything.
/// </summary>
public sealed record EvaluateScoringModelRequest
{
    /// <summary>
    /// The value to use for each criterion, identified by criterion id.
    /// </summary>
    public List<CriterionValue> CriterionValues { get; set; } = [];

    public EvaluateScoringModelQuery ToQuery(Guid scoringModelId)
    {
        return new EvaluateScoringModelQuery(
            scoringModelId,
            CriterionValues
                .Select(cv => new EvaluateScoringModelQuery.CriterionValue(cv.CriterionId, cv.Value))
                .ToList());
    }

    /// <summary>The value to use for one criterion when evaluating a scoring model.</summary>
    public sealed record CriterionValue
    {
        /// <summary>Id of the criterion in the scoring model being evaluated. Every criterion of the model needs a value; if an id appears more than once, the last value wins.</summary>
        public Guid CriterionId { get; set; }

        /// <summary>The numeric value to use for the criterion, such as the value of the chosen rating level.</summary>
        public decimal Value { get; set; }
    }
}

public sealed class EvaluateScoringModelRequestValidator : AbstractValidator<EvaluateScoringModelRequest>
{
    public EvaluateScoringModelRequestValidator()
    {
        RuleForEach(x => x.CriterionValues).ChildRules(cv =>
            cv.RuleFor(c => c.CriterionId).NotEmpty());
    }
}
