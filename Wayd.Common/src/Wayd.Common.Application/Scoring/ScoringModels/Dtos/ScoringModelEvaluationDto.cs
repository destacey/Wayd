namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// The result of evaluating a scoring model against a set of supplied criterion values. Carries every
/// output value (in evaluation order) plus the primary score, so callers can preview formula results.
/// </summary>
public sealed record ScoringModelEvaluationDto
{
    /// <summary>Value of the model's primary output: the score.</summary>
    public decimal PrimaryValue { get; set; }

    /// <summary>Value of every output, in evaluation order.</summary>
    public required List<ScoringModelOutputValueDto> Outputs { get; set; }
}

/// <summary>
/// A single named output value produced by an evaluation.
/// </summary>
public sealed record ScoringModelOutputValueDto
{
    /// <summary>The output's token.</summary>
    public required string Token { get; set; }

    /// <summary>The output's name.</summary>
    public required string Name { get; set; }

    /// <summary>The value the output's formula produced.</summary>
    public decimal Value { get; set; }

    /// <summary>Whether the output is the model's primary score.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Position of the output in evaluation order, starting at 1.</summary>
    public int Order { get; set; }
}
