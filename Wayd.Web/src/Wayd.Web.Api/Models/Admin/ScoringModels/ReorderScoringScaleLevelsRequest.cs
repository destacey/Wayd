using Wayd.Common.Application.Scoring.ScoringModels.Commands;

namespace Wayd.Web.Api.Models.Admin.ScoringModels;

/// <summary>Sets the order of a rating scale's levels in a proposed scoring model; <c>orderedLevelIds</c> must list every level of the scale exactly once.</summary>
public sealed record ReorderScoringScaleLevelsRequest
{
    /// <summary>
    /// The ordered list of rating level IDs representing the desired order.
    /// </summary>
    public List<Guid> OrderedLevelIds { get; set; } = [];

    public ReorderScoringScaleLevelsCommand ToReorderScoringScaleLevelsCommand(Guid scoringModelId, Guid scaleId)
    {
        return new ReorderScoringScaleLevelsCommand(scoringModelId, scaleId, OrderedLevelIds);
    }
}

public sealed class ReorderScoringScaleLevelsRequestValidator : AbstractValidator<ReorderScoringScaleLevelsRequest>
{
    public ReorderScoringScaleLevelsRequestValidator()
    {
        RuleFor(x => x.OrderedLevelIds)
            .NotEmpty();
    }
}
