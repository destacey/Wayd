using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Identity;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>One status transition in a project's status history.</summary>
public sealed record ProjectStatusHistoryDto : IMapFrom<ProjectStatusHistory>
{
    /// <summary>The status history entry's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The id of the project whose status changed.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>
    /// The status the project moved out of, or null when the project entered its initial state.
    /// </summary>
    public LifecycleNavigationDto? FromStatus { get; set; }

    /// <summary>
    /// The status the project moved into.
    /// </summary>
    public required LifecycleNavigationDto ToStatus { get; set; }

    /// <summary>
    /// The employee who made the change, or null when it was made by the system or by a user with no
    /// employee link at the time.
    /// </summary>
    public NavigationDto? ChangedBy { get; set; }

    /// <summary>
    /// Whether the change was made by the system rather than a person. Use this, not a null
    /// <c>changedBy</c>, to tell the two apart: a signed-in user with no employee link also has a null
    /// <c>changedBy</c>.
    /// </summary>
    /// <remarks>
    /// Resolved from the recorded user account, so such a user is never reported as the system.
    /// </remarks>
    public bool ChangedBySystem { get; set; }

    /// <summary>When the transition occurred.</summary>
    public Instant ChangedOn { get; set; }

    /// <summary>
    /// Whether the row was recorded as the transition happened or reconstructed from the audit trail.
    /// </summary>
    public required SimpleNavigationDto Source { get; set; }

    /// <summary>Why the transition was made. Required for a backward transition (reversing a decision already taken); null for forward transitions.</summary>
    public string? Reason { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectStatusHistory, ProjectStatusHistoryDto>()
            .Map(dest => dest.FromStatus, src => src.FromStatus.HasValue
                ? LifecycleNavigationDto.FromEnum(src.FromStatus.Value)
                : null)
            .Map(dest => dest.ToStatus, src => LifecycleNavigationDto.FromEnum(src.ToStatus))
            .Map(dest => dest.Source, src => SimpleNavigationDto.FromEnum(src.Source))
            .Map(dest => dest.ChangedBy, src => src.ChangedByEmployee != null
                ? NavigationDto.Create(src.ChangedByEmployee.Id, src.ChangedByEmployee.Key, src.ChangedByEmployee.Name.DisplayName)
                : null)
            .Map(dest => dest.ChangedBySystem, src => src.ChangedByUserId == SystemUser.Id);
    }
}
