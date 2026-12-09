using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// A status value together with the lifecycle category it belongs to, such as a project or portfolio status.
/// </summary>
public record LifecycleNavigationDto
{
    /// <summary>Numeric code of the status.</summary>
    public int Id { get; set; }

    /// <summary>Display name of the status, such as Proposed or Active.</summary>
    [Required]
    public required string Name { get; set; }

    /// <summary>
    /// Lifecycle category the status belongs to: NotStarted, Active, Completed or Canceled, or Unknown when the status
    /// has none.
    /// </summary>
    [Required]
    public required string LifecycleCategory { get; set; }

    public static LifecycleNavigationDto FromEnum<T>(T value) where T : struct, Enum
    {
        return new()
        {
            Id = (int)(object)value,
            Name = value.GetDisplayName(),
            LifecycleCategory = value.GetDisplayGroupName() ?? "Unknown"
        };
    }

    public static LifecycleNavigationDto FromEnum<T>(int value) where T : struct, Enum
    {
        return new()
        {
            Id = value,
            Name = ((T)(object)value).GetDisplayName(),
            LifecycleCategory = ((T)(object)value).GetDisplayGroupName() ?? "Unknown"
        };
    }
}
