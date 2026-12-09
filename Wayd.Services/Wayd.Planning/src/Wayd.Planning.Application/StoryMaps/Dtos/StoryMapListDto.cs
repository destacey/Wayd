using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Extensions;
using Wayd.Planning.Domain.Enums;
using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>
/// A Story Map summarised for lists: name, description, owners, access and status, without its content.
/// </summary>
public sealed record StoryMapListDto : IMapFrom<StoryMap>
{
    /// <summary>The story map's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The story map's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The story map's name.</summary>
    public required string Name { get; set; }
    /// <summary>What the story map is about, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>The map's status, by display name: Active, or Removed once it is archived. An archived map cannot be changed.</summary>
    public required string Status { get; set; }

    /// <summary>
    /// Public: anyone with the Story Maps View permission can see the map. Private: only its owners and editors.
    /// </summary>
    public Visibility Visibility { get; set; }

    /// <summary>
    /// Who can change a public map's content: anyone who can view it, or only its owners and editors.
    /// </summary>
    public StoryMapEditAccess EditAccess { get; set; }

    /// <summary>
    /// The employees who own the map.
    /// </summary>
    public List<EmployeeNavigationDto> Owners { get; set; } = [];

    /// <summary>
    /// Whether the caller manages the map, as an owner or a Story Maps administrator. Always false for a read-only
    /// token or an account with no linked employee.
    /// </summary>
    public bool CanManage { get; set; }

    /// <summary>
    /// Whether the caller can change the map's content. Says nothing about whether the map is archived. Always false
    /// for a read-only token or an account with no linked employee.
    /// </summary>
    public bool CanEdit { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<StoryMap, StoryMapListDto>()
            .Map(dest => dest.Status, src => src.Status.GetDisplayName())
            .Map(dest => dest.Owners, src => src.Owners.OrderBy(o => o.Employee!.Name.FirstName).ThenBy(o => o.Employee!.Name.LastName).Select(o => EmployeeNavigationDto.From(o.Employee!)))
            .Ignore(dest => dest.CanManage)
            .Ignore(dest => dest.CanEdit);
    }
}
