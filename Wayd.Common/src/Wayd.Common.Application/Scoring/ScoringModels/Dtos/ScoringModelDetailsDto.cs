using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// A scoring model: its family's identity with one version's criteria, rating scales and outputs, each in display
/// order. Mapped from that version. The get-scoring-model endpoint returns the version the model is shown by — the
/// current version, or the draft until one is activated.
/// </summary>
public sealed record ScoringModelDetailsDto : IMapFrom<ScoringModel>
{
    /// <summary>The scoring model's id: its family's, which portfolios and intake desks are assigned.</summary>
    public Guid Id { get; set; }

    /// <summary>The scoring model's numeric key, unique across scoring models.</summary>
    public int Key { get; set; }

    /// <summary>The scoring model's name, such as WSJF.</summary>
    public required string Name { get; set; }

    /// <summary>What the model is for and when to use it.</summary>
    public required string Description { get; set; }

    /// <summary>
    /// The model's lifecycle state: 1 Proposed, still being defined and editable; 2 Active, available for scoring; 3
    /// Archived, kept for reference.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>
    /// The id of the version these criteria, scales and outputs belong to. The endpoints that edit, activate or
    /// evaluate a definition take this id.
    /// </summary>
    public Guid VersionId { get; set; }

    /// <summary>The version's number within the model, from 1.</summary>
    public int Version { get; set; }

    /// <summary>
    /// The version's own lifecycle state: 1 Proposed, a draft; 2 Active, the model's current version; 3 Superseded,
    /// replaced by a later version.
    /// </summary>
    public required SimpleNavigationDto VersionState { get; set; }

    /// <summary>What the version changes, as its author described it; null when none was given.</summary>
    public string? ChangeNote { get; set; }

    /// <summary>The criteria items are rated on, in display order.</summary>
    public required List<ScoringModelCriterionDto> Criteria { get; set; }

    /// <summary>The rating scales criteria can be rated against, in display order.</summary>
    public required List<ScoringScaleDto> Scales { get; set; }

    /// <summary>The computed outputs, in evaluation order; exactly one is the primary score.</summary>
    public required List<ScoringModelOutputDto> Outputs { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringModel, ScoringModelDetailsDto>()
            .Map(dest => dest.Id, src => src.FamilyId)
            .Map(dest => dest.Key, src => src.Family!.Key)
            .Map(dest => dest.Name, src => src.Family!.Name)
            .Map(dest => dest.Description, src => src.Family!.Description)
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(
                src.Family!.State == ScoringModelFamilyState.Archived
                    ? ScoringModelState.Archived
                    // An Active version is its family's current one, which spares a caller that loaded only it the family's
                    // other versions.
                    : src.State == ScoringModelVersionState.Active || src.Family.Versions.Any(v => v.State == ScoringModelVersionState.Active)
                        ? ScoringModelState.Active
                        : ScoringModelState.Proposed))
            .Map(dest => dest.VersionId, src => src.Id)
            .Map(dest => dest.Version, src => src.Version)
            .Map(dest => dest.VersionState, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.ChangeNote, src => src.ChangeNote)
            .Map(dest => dest.Criteria, src => src.Criteria.OrderBy(c => c.Order))
            .Map(dest => dest.Scales, src => src.Scales.OrderBy(s => s.Order))
            .Map(dest => dest.Outputs, src => src.Outputs.OrderBy(o => o.Order));
    }
}
