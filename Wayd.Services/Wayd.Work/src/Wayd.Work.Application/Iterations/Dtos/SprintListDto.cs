using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.Application.Iterations.Dtos;

/// <summary>A team's sprint in a sprint list, with its dates and state.</summary>
public sealed record SprintListDto : IMapFrom<Iteration>
{
    /// <summary>The sprint's id.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The sprint's unique key, an alternate to its <c>id</c>. Endpoints differ in which of the two they accept; a uuid parameter takes the id.
    /// </summary>
    public int Key { get; set; }

    /// <summary>
    /// The name of the sprint.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The sprint's state now, worked out from its actual and default dates when read.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>
    /// The first planned day of the sprint.
    /// </summary>
    public LocalDate Start { get; set; }

    /// <summary>
    /// The last planned day of the sprint, included in it.
    /// </summary>
    public LocalDate End { get; set; }

    /// <summary>The team or team of teams the sprint belongs to.</summary>
    public required WorkTeamNavigationDto Team { get; set; }

    /// <summary>
    /// When the team started the sprint, if it did.
    /// </summary>
    public Instant? Started { get; set; }

    /// <summary>
    /// When the team completed the sprint, if it did.
    /// </summary>
    public Instant? Completed { get; set; }

    /// <summary>
    /// Whether the sprint is comparable with the team's other sprints. A non-standard sprint is left out of
    /// the team's sprint metrics. Worked out when read: see <c>sprintTypeSource</c>.
    /// </summary>
    public SprintType SprintType { get; set; }

    /// <summary>
    /// Where <c>sprintType</c> came from: the team, the mapped planning interval iteration's category,
    /// or the default.
    /// </summary>
    public SprintTypeSource SprintTypeSource { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Iteration, SprintListDto>()
            .Map(dest => dest.Start, src => src.DateRange.Start)
            .Map(dest => dest.End, src => src.DateRange.End)
            .Map(dest => dest.Team, src => src.Team)
            .Ignore(dest => dest.State)
            .Ignore(dest => dest.SprintType)
            .Ignore(dest => dest.SprintTypeSource);
    }
}
