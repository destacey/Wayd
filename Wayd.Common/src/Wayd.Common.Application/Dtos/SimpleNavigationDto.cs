using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// A compact reference to a value with a numeric id and a display name, such as an enum value or a lookup entry.
/// </summary>
public record SimpleNavigationDto
{
    /// <summary>Numeric id of the value.</summary>
    [Required]
    public int Id { get; set; }

    /// <summary>Display name of the value.</summary>
    [Required]
    public required string Name { get; set; }

    public static SimpleNavigationDto Create(int id, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new()
        {
            Id = id,
            Name = name
        };
    }

    public static SimpleNavigationDto FromEnum<T>(T value) where T : struct, Enum
    {
        return new()
        {
            Id = (int)(object)value,
            Name = value.GetDisplayName()
        };
    }

    public static SimpleNavigationDto FromEnum<T>(int value) where T : struct, Enum
    {
        return new()
        {
            Id = value,
            Name = ((T)(object)value).GetDisplayName()
        };
    }
}
