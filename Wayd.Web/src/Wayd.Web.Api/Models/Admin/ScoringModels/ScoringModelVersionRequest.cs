using Wayd.Common.Application.Scoring.ScoringModels.Commands;

namespace Wayd.Web.Api.Models.Admin.ScoringModels;

/// <summary>What a scoring model version changes: given when it is created, and editable while it is a draft.</summary>
public sealed record ScoringModelVersionRequest
{
    /// <summary>What the version changes, such as "Added Strategic Fit"; omit or leave empty for none.</summary>
    public string? ChangeNote { get; set; }

    public CreateScoringModelVersionCommand ToCreateCommand(Guid scoringModelId) => new(scoringModelId, ChangeNote);

    public UpdateScoringModelVersionCommand ToUpdateCommand(Guid versionId) => new(versionId, ChangeNote);
}

public sealed class ScoringModelVersionRequestValidator : AbstractValidator<ScoringModelVersionRequest>
{
    public ScoringModelVersionRequestValidator()
    {
        RuleFor(x => x.ChangeNote)
            .MaximumLength(256);
    }
}
