using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// A scoring model as listed: its family's identity with the version it is shown by — the current version, or the
/// draft until one is activated — and counts of that version's parts in place of the parts themselves. Mapped from
/// that version.
/// </summary>
public sealed record ScoringModelListDto : IMapFrom<ScoringModel>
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
    /// The model's lifecycle state: 1 Proposed, no version activated yet; 2 Active, available for scoring; 3
    /// Archived, no longer assignable.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>The id of the version shown: the model's current version, or its draft when none is active.</summary>
    public Guid VersionId { get; set; }

    /// <summary>The shown version's number within the model, from 1.</summary>
    public int Version { get; set; }

    /// <summary>Number of criteria in the shown version.</summary>
    public int CriterionCount { get; set; }

    /// <summary>Number of rating scales in the shown version.</summary>
    public int ScaleCount { get; set; }

    /// <summary>Number of outputs in the shown version.</summary>
    public int OutputCount { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringModel, ScoringModelListDto>()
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
            .Map(dest => dest.CriterionCount, src => src.Criteria.Count)
            .Map(dest => dest.ScaleCount, src => src.Scales.Count)
            .Map(dest => dest.OutputCount, src => src.Outputs.Count);
    }
}
