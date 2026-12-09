using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.Application.Iterations.Dtos;

/// <summary>
/// A team's sprint with its dates, lifecycle state, calendar and what the caller may do with it; returned by the
/// get-sprint operation.
/// </summary>
public sealed record SprintDetailsDto : IMapFrom<Iteration>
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
    /// Whether the sprint's team is active. An inactive team's allocations can no longer be added to, so its
    /// capacity plan is read-only.
    /// </summary>
    public bool TeamIsActive { get; set; }

    /// <summary>The link to the sprint in the outside system it came from, when it has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>
    /// When the team started the sprint, if it did.
    /// </summary>
    public Instant? Started { get; set; }

    /// <summary>
    /// When the team completed the sprint, if it did.
    /// </summary>
    public Instant? Completed { get; set; }

    /// <summary>
    /// When the sprint became Active: <c>started</c>, or by default the start of its first planned day
    /// in <c>timeZone</c>, never before the previous sprint ended. <c>state</c> is Future before
    /// it. Null for a sprint whose team is not mapped or that has no planned dates.
    /// </summary>
    public Instant? ActiveFrom { get; set; }

    /// <summary>
    /// When the sprint stops being Active, exclusive: <c>completed</c>, or by default the end of its last
    /// planned day, cut to the next sprint's start where the two overlap. A sprint that runs to the end of a day
    /// ends at the next midnight, so its last day is the one before.
    /// </summary>
    public Instant? ActiveUntil { get; set; }

    /// <summary>
    /// The IANA time zone the sprint's planned days are counted in: its team's on the planned start.
    /// </summary>
    public string? TimeZone { get; set; }

    /// <summary>
    /// Days within the sprint the whole team is off for some or all of beyond its working week and holiday
    /// calendar, such as an offsite, in date order. Those managing the sprint (<c>canManageSprint</c>) can change
    /// them.
    /// </summary>
    public IReadOnlyList<TeamDayOffDto> TeamDaysOff { get; set; } = [];

    /// <summary>
    /// How many hours a working day has, the system's scheduling setting: a team day off entered in hours is a
    /// share of it.
    /// </summary>
    public decimal WorkingDayHours { get; set; }

    /// <summary>
    /// The holidays in the team's calendar during the sprint's planned dates, or the system default calendar's when
    /// the team names none: days the team is already off, so never a team day off. Empty without a team or dates.
    /// </summary>
    public IReadOnlyList<LocalDate> Holidays { get; set; } = [];

    /// <summary>
    /// The days of the week the team works during the sprint, from its operating model on the sprint's planned
    /// start. Empty without a team or dates.
    /// </summary>
    public IReadOnlyList<IsoDayOfWeek> WorkingDays { get; set; } = [];

    /// <summary>
    /// Whether the sprint is comparable with the team's other sprints. A non-standard sprint is left out of
    /// the team's sprint metrics. Worked out when read: see <c>sprintTypeSource</c>.
    /// </summary>
    public SprintType SprintType { get; set; }

    /// <summary>
    /// Where <c>sprintType</c> came from: the team, the mapped planning interval iteration's category,
    /// or the default. Those managing the sprint (<c>canManageSprint</c>) can set or clear the team's.
    /// </summary>
    public SprintTypeSource SprintTypeSource { get; set; }

    /// <summary>
    /// Whether the source system plans this sprint to overlap the team's previous sprint.
    /// </summary>
    public bool OverlapsPreviousSprint { get; set; }

    /// <summary>
    /// Whether the source system plans this sprint to overlap the team's next sprint.
    /// </summary>
    public bool OverlapsNextSprint { get; set; }

    /// <summary>
    /// Whether the caller may start, complete or reopen the sprint: a member of its team or team of teams
    /// holding the permission, or an administrator.
    /// </summary>
    public bool CanManageSprint { get; set; }

    /// <summary>Whether the sprint's lifecycle allows starting it now, whoever asks.</summary>
    public bool CanStart { get; set; }

    /// <summary>
    /// The moments the sprint can be recorded as started, now or earlier. Null when it can't be started.
    /// </summary>
    public InstantWindowDto? StartWindow { get; set; }

    /// <summary>Whether the sprint's lifecycle allows completing it now, whoever asks.</summary>
    public bool CanComplete { get; set; }

    /// <summary>
    /// The moments the sprint can be recorded as completed, now or earlier. Null when it can't be completed.
    /// </summary>
    public InstantWindowDto? CompleteWindow { get; set; }

    /// <summary>Whether the sprint's lifecycle allows reopening it now, whoever asks.</summary>
    public bool CanReopen { get; set; }

    /// <summary>
    /// Another sprint of the team that is still open, which starting this one completes.
    /// </summary>
    public NavigationDto? OpenSprint { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Iteration, SprintDetailsDto>()
            .Ignore(dest => dest.State)
            .Map(dest => dest.Start, src => src.DateRange.Start)
            .Map(dest => dest.End, src => src.DateRange.End)
            .Map(dest => dest.Team, src => src.Team)
            .Map(dest => dest.TeamIsActive, src => src.Team != null && src.Team.IsActive)
            .Map(dest => dest.SourceLink, src => src.SourceSystem == null ? null : SourceLinkDto.Create(src.SourceSystem.SprintUrlTemplate, src.SourceSystem.SystemName, src.OwnershipInfo.ExternalId, src.SourceSystem.LinkValues()))
            .Map(dest => dest.TeamDaysOff, src => src.TeamDaysOff.Select(TeamDayOffDto.From).ToList())
            .Ignore(dest => dest.ActiveFrom)
            .Ignore(dest => dest.ActiveUntil)
            .Ignore(dest => dest.TimeZone)
            .Ignore(dest => dest.WorkingDayHours)
            .Ignore(dest => dest.Holidays)
            .Ignore(dest => dest.WorkingDays)
            .Ignore(dest => dest.SprintType)
            .Ignore(dest => dest.SprintTypeSource)
            .Ignore(dest => dest.OverlapsPreviousSprint)
            .Ignore(dest => dest.OverlapsNextSprint)
            .Ignore(dest => dest.CanManageSprint)
            .Ignore(dest => dest.CanStart)
            .Ignore(dest => dest.StartWindow!)
            .Ignore(dest => dest.CanComplete)
            .Ignore(dest => dest.CompleteWindow!)
            .Ignore(dest => dest.CanReopen)
            .Ignore(dest => dest.OpenSprint!);
    }
}
