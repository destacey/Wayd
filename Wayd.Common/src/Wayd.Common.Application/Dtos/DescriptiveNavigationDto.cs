using System.ComponentModel.DataAnnotations;
using Wayd.Common.Domain.Interfaces;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// A compact reference to another record: its id, human-readable key and name, enough to show and link to it.
/// </summary>
public record NavigationDto<TId, TKey>
{
    public NavigationDto() { }

    public NavigationDto(TId id, TKey key, string name)
    {
        Id = id;
        Key = key;
        Name = name;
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
}

/// <summary>A compact reference to another record with a GUID id and a numeric key.</summary>
public record NavigationDto : NavigationDto<Guid, int>
{
    public static NavigationDto Create(Guid id, int key, string name)
    => new()
    {
        Id = id,
        Key = key,
        Name = name
    };

    /// <summary>
    /// Creates a NavigationDto from any entity implementing INavigable.
    /// </summary>
    public static NavigationDto FromNavigable<T>(T entity) where T : INavigable
    {
        return new NavigationDto
        {
            Id = entity.Id,
            Key = entity.Key,
            Name = entity.Name
        };
    }
}
