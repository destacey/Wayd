using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.WorkProcesses.Dtos;

/// <summary>
/// A work process: the set of work types, statuses and workflows a workspace uses; returned by the get-work-process
/// operation.
/// </summary>
public sealed record WorkProcessDto : IMapFrom<WorkProcess>
{
    /// <summary>The work process's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work process's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }

    /// <summary>The work process's name.</summary>
    public required string Name { get; set; }

    /// <summary>The work process's description; null when it has none.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Who can change the work process: Owned (Wayd users), Managed (written by a sync from an external system; users
    /// cannot change it) or System (built into Wayd).
    /// </summary>
    public required SimpleNavigationDto Ownership { get; set; }

    /// <summary>Whether the work process is active.</summary>
    public bool IsActive { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkProcess, WorkProcessDto>()
            .Map(dest => dest.Ownership, src => SimpleNavigationDto.FromEnum(src.OwnershipInfo.Ownership));
    }
}
