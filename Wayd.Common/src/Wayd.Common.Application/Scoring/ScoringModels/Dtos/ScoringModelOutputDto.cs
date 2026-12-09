using Mapster;
using Wayd.Common.Domain.Scoring;

namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// An output of a scoring model: a value computed by a formula over criterion tokens and earlier outputs' tokens.
/// </summary>
public sealed record ScoringModelOutputDto : IMapFrom<ScoringModelOutput>
{
    /// <summary>The output's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The output's name, such as Cost of Delay.</summary>
    public required string Name { get; set; }

    /// <summary>
    /// Short identifier later outputs' formulas use to refer to this output, such as CoD; unique within the model
    /// across criteria and outputs.
    /// </summary>
    public required string Token { get; set; }

    /// <summary>
    /// Arithmetic expression computing the output, over criterion tokens and the tokens of outputs before it, such as
    /// (BV + TC) / JS.
    /// </summary>
    public required string Formula { get; set; }

    /// <summary>Whether this output is the model's score; exactly one output per model is primary.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Position of the output in evaluation order, starting at 1.</summary>
    public int Order { get; set; }
}
