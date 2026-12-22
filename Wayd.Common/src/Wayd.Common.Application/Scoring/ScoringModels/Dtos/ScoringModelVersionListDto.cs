using Mapster;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Scoring;

namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// One version of a scoring model in its list of versions: its number, state and change note, with counts of its
/// parts in place of the parts themselves.
/// </summary>
public sealed record ScoringModelVersionListDto : IMapFrom<ScoringModel>
{
    /// <summary>The version's id, which the version endpoints take.</summary>
    public Guid Id { get; set; }

    /// <summary>The version's number within the model, from 1.</summary>
    public int Version { get; set; }

    /// <summary>
    /// The version's lifecycle state: 1 Proposed, a draft; 2 Active, the model's current version, which new scores are
    /// taken with; 3 Superseded, replaced by a later version and kept so older scores show what they were scored on.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>What the version changes, as its author described it; null when none was given.</summary>
    public string? ChangeNote { get; set; }

    /// <summary>How many criteria the version has.</summary>
    public int CriterionCount { get; set; }

    /// <summary>How many rating scales the version has.</summary>
    public int ScaleCount { get; set; }

    /// <summary>How many outputs the version has.</summary>
    public int OutputCount { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringModel, ScoringModelVersionListDto>()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.Version, src => src.Version)
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.ChangeNote, src => src.ChangeNote)
            .Map(dest => dest.CriterionCount, src => src.Criteria.Count)
            .Map(dest => dest.ScaleCount, src => src.Scales.Count)
            .Map(dest => dest.OutputCount, src => src.Outputs.Count);
    }
}
