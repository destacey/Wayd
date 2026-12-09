using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Planning.Application.EstimationScales.Dtos;

/// <summary>
/// An estimation scale with its current version, the values anything newly choosing the scale votes on.
/// </summary>
public class EstimationScaleDto
{
    /// <summary>The estimation scale's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The estimation scale's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The scale's display name, such as Fibonacci or T-Shirt Sizes.</summary>
    public required string Name { get; set; }
    /// <summary>What the scale is for, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>Whether new poker sessions can choose the scale. Sessions already using an inactive scale keep it.</summary>
    public bool IsActive { get; set; }

    /// <summary>The latest published version.</summary>
    public required EstimationScaleVersionDto CurrentVersion { get; set; }

    /// <summary>
    /// Maps a scale loaded with its versions.
    /// </summary>
    public static EstimationScaleDto From(EstimationScale scale) => new()
    {
        Id = scale.Id,
        Key = scale.Key,
        Name = scale.Name,
        Description = scale.Description,
        IsActive = scale.IsActive,
        CurrentVersion = EstimationScaleVersionDto.From(scale.CurrentVersion),
    };
}
