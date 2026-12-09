using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// A compact reference to another record that also carries its description: its id, human-readable key, name and
/// description.
/// </summary>
public record DescriptiveNavigationDto<TId, TKey>
{
    public DescriptiveNavigationDto() { }

    public DescriptiveNavigationDto(TId id, TKey key, string name, string? description)
    {
        Id = id;
        Key = key;
        Name = name;
        Description = description;
    }

    /// <summary>The referenced record's id.</summary>
    [Required]
    public required TId Id { get; set; }

    /// <summary>The referenced record's human-readable key, shown in place of the id in the UI and in URLs.</summary>
    [Required]
    public required TKey Key { get; set; }

    /// <summary>The referenced record's name.</summary>
    [Required]
    public required string Name { get; set; }

    /// <summary>The referenced record's description; null when it has none.</summary>
    public string? Description { get; set; }
}

/// <summary>A compact reference, with description, to another record with a GUID id and a numeric key.</summary>
public record DescriptiveNavigationDto : DescriptiveNavigationDto<Guid, int>
{
    public static DescriptiveNavigationDto Create(Guid id, int key, string name, string? description)
    => new()
    {
        Id = id,
        Key = key,
        Name = name,
        Description = description
    };
}
