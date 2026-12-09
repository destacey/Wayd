using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Planning.Application.EstimationScales.Dtos;

/// <summary>
/// Identifies an estimation scale from a record that uses it.
/// </summary>
public sealed class EstimationScaleNavigationDto : IMapFrom<EstimationScale>
{
    /// <summary>The estimation scale's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The estimation scale's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The scale's display name.</summary>
    public required string Name { get; set; }
}
