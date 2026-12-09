using System.ComponentModel.DataAnnotations;

namespace Wayd.Work.Application.WorkProjects.Dtos;

/// <summary>A compact reference to a project that work items count toward.</summary>
public sealed record WorkProjectNavigationDto : IMapFrom<WorkProject>
{
    /// <summary>The project's id.</summary>
    [Required]
    public required Guid Id { get; set; }

    /// <summary>The project's key, its short unique code.</summary>
    [Required]
    public required string Key { get; set; }

    /// <summary>The project's name.</summary>
    [Required]
    public required string Name { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkProject, WorkProjectNavigationDto>()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.Key, src => src.Key.Value)
            .Map(dest => dest.Name, src => src.Name);
    }
}
