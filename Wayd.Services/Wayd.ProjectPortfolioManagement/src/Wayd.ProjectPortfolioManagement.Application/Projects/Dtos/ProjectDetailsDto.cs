using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project in full, as returned when reading a single project.</summary>
public sealed record ProjectDetailsDto
{
    /// <summary>The project's id.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The project's unique key, an alternate to its <c>id</c>. Endpoints differ in which of the two they accept; a uuid parameter takes the id.
    /// </summary>
    public required string Key { get; set; }

    /// <summary>
    /// The name of the project.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// A concise summary of what the project delivers and its scope.
    /// </summary>
    public required string Description { get; set; }

    /// <summary>
    /// The strategic justification for the project — why it should be funded.
    /// Captures the problem being solved or opportunity being pursued and the strategic rationale.
    /// </summary>
    public string? BusinessCase { get; set; }

    /// <summary>
    /// The specific, measurable outcomes expected upon successful delivery.
    /// Examples: revenue growth, cost savings, compliance achievement, efficiency improvements.
    /// </summary>
    public string? ExpectedBenefits { get; set; }

    /// <summary>
    /// The current status of the project.
    /// </summary>
    public required LifecycleNavigationDto Status { get; set; }

    /// <summary>
    /// The expenditure category associated with the project.
    /// </summary>
    public required SimpleNavigationDto ExpenditureCategory { get; set; }

    /// <summary>
    /// The project start date.
    /// </summary>
    public LocalDate? Start { get; set; }

    /// <summary>
    /// The project end date.
    /// </summary>
    public LocalDate? End { get; set; }

    /// <summary>
    /// The portfolio associated with this project.
    /// </summary>
    public required NavigationDto Portfolio { get; set; }

    /// <summary>
    /// The program associated with this project.
    /// </summary>
    public NavigationDto? Program { get; set; }

    /// <summary>
    /// The sponsors of the project.
    /// </summary>
    public required List<EmployeeNavigationDto> ProjectSponsors { get; set; } = [];

    /// <summary>
    /// The owners of the project.
    /// </summary>
    public required List<EmployeeNavigationDto> ProjectOwners { get; set; } = [];

    /// <summary>
    /// The managers of the project.
    /// </summary>
    public required List<EmployeeNavigationDto> ProjectManagers { get; set; } = [];

    /// <summary>
    /// The members of the project team.
    /// </summary>
    public required List<EmployeeNavigationDto> ProjectMembers { get; set; } = [];

    /// <summary>
    /// The strategic themes associated with this project.
    /// </summary>
    public required List<NavigationDto> StrategicThemes { get; set; } = [];

    /// <summary>
    /// The strategic initiatives this project is supporting.
    /// </summary>
    public required List<NavigationDto> StrategicInitiatives { get; set; } = [];

    /// <summary>
    /// The project lifecycle assigned to this project.
    /// </summary>
    public DescriptiveNavigationDto? ProjectLifecycle { get; set; }

    /// <summary>
    /// The project stages, ordered by display order.
    /// </summary>
    public List<ProjectStageListDto> Stages { get; set; } = [];

    /// <summary>
    /// The current (non-expired) health check for this project, or null if none exists.
    /// </summary>
    public ProjectHealthCheckDto? HealthCheck { get; set; }

    /// <summary>
    /// Whether the current user can manage this project (record health checks, scores, and other
    /// delivery-management actions). True when the user is an Owner or Manager of the project, its
    /// portfolio, or its program, or holds the domain-wide PPM administrator grant. Sponsors and project
    /// Members are excluded.
    /// </summary>
    /// <remarks>
    /// May be elevated by a second-pass portfolio/program check in the query handler.
    /// </remarks>
    public bool CanManageProject { get; set; }

    /// <summary>
    /// How many changes the project record and its deliverables have been through. Send it back as
    /// <c>expectedRevision</c> on a deliverable change: a project changed since refuses it with a conflict.
    /// </summary>
    public int Revision { get; set; }

    /// <summary>
    /// The earlier statuses this project can be reverted to right now, in lifecycle order; empty when it is
    /// already at the start of its lifecycle, meets no target's requirements — a project cancelled from
    /// Proposed with no lifecycle or dates offers nothing — or belongs to a closed program or a closed or
    /// archived portfolio. Each listed status is a revert the server will accept, provided the caller can
    /// manage the project.
    /// </summary>
    /// <remarks>
    /// Computed by the aggregate's own rule, so the actions offered cannot drift from the transitions that
    /// will actually be accepted.
    ///
    /// Populated by <see cref="ResolveBackwardStatusTargets"/>, not by the mapping — it is empty on a DTO
    /// straight out of the projection.
    ///
    /// Reverting additionally requires <see cref="CanManageProject"/>, which this does not reflect.
    /// </remarks>
    public List<LifecycleNavigationDto> BackwardStatusTargets { get; set; } = [];

    /// <summary>
    /// Whether the project can be deleted: it is Proposed and has never left Proposed. A project approved
    /// and then reverted to Proposed keeps its status history, so it cannot be deleted.
    /// </summary>
    /// <remarks>
    /// Evaluated by the aggregate's own rule (<see cref="Project.IsDeletable"/>). Deleting additionally
    /// requires the Delete permission, <see cref="CanManageProject"/>, and a portfolio that is not archived,
    /// none of which this reflects.
    /// </remarks>
    public bool CanBeDeleted { get; set; }

    /// <summary>
    /// Whether the project belongs to a closed program (Completed or Canceled) or a closed or archived
    /// portfolio. Nothing under a closed parent may be reopened, so such a project offers no
    /// <see cref="BackwardStatusTargets"/>.
    /// </summary>
    /// <remarks>Evaluated by the aggregate's own rule (<see cref="Project.HasClosedParent"/>).</remarks>
    public bool HasClosedParent { get; set; }

    /// <summary>
    /// Fills <see cref="BackwardStatusTargets"/>. Call this on any <see cref="ProjectDetailsDto"/> returned
    /// to a caller that offers status actions.
    /// </summary>
    /// <remarks>
    /// Reads only already-projected fields, so it needs no extra query. The rule lives in
    /// <see cref="ProjectStatusLifecycle"/>, shared with the aggregate, so the offered list cannot disagree
    /// with what a revert will accept.
    /// </remarks>
    public void ResolveBackwardStatusTargets()
    {
        if (HasClosedParent)
        {
            BackwardStatusTargets = [];
            return;
        }

        BackwardStatusTargets = [.. ProjectStatusLifecycle
            .RevertableStatuses(
                (ProjectStatus)Status.Id,
                hasLifecycle: ProjectLifecycle is not null,
                hasDateRange: Start.HasValue && End.HasValue)
            .Select(LifecycleNavigationDto.FromEnum)];
    }

    /// <summary>
    /// The scoring model assigned to the project's portfolio, or null if scoring is not enabled.
    /// </summary>
    public NavigationDto? PortfolioScoringModel { get; set; }

    /// <summary>
    /// A summary of the project's most recent score, or null if it has not been scored.
    /// </summary>
    public ScoreSummaryDto? CurrentScore { get; set; }

    /// <summary>
    /// The project's fractional rank sort key within its portfolio: an opaque value, not the displayed
    /// position. Every project is ranked from creation. Sort ascending to order projects by rank; not for
    /// display.
    /// </summary>
    /// <remarks>
    /// The same value as the domain <c>Project.Rank</c>; the client uses it to order the ranking board and
    /// drive reorder logic.
    /// </remarks>
    public double Rank { get; set; }

    /// <summary>
    /// Creates a TypeAdapterConfig that maps <see cref="Project"/> to <see cref="ProjectDetailsDto"/>,
    /// including the current health check and the project-level <see cref="CanManageProject"/> hint. The only
    /// supported mapping path for this DTO: there is no global Mapster registration, so
    /// <c>project.Adapt&lt;ProjectDetailsDto&gt;()</c> or <c>ProjectToType&lt;ProjectDetailsDto&gt;()</c> without
    /// this config yields a null health check and a false <see cref="CanManageProject"/>.
    /// </summary>
    /// <param name="now">The current time, used to filter expired health checks.</param>
    /// <param name="employeeId">The current user's linked employee, or null when unauthenticated.</param>
    /// <param name="isPpmAdministrator">
    /// Whether the current user holds the domain-wide PPM administrator grant, which substitutes for role
    /// membership. When true the hint is satisfied outright and the query handler's ancestor second pass
    /// is skipped.
    /// </param>
    public static TypeAdapterConfig CreateTypeAdapterConfig(Instant now, Guid? employeeId, bool isPpmAdministrator = false)
    {
        var cfg = new TypeAdapterConfig();
        ProjectStageListDto.RegisterMapping(cfg);

        cfg.NewConfig<Project, ProjectDetailsDto>()
            .Map(dest => dest.Key, src => src.Key.Value)
            .Map(dest => dest.Status, src => LifecycleNavigationDto.FromEnum(src.Status))
            // Do not map BackwardStatusTargets here. This config is used with ProjectToType, so every
            // clause must translate to SQL, and building the list calls FromEnum inside a Select over a
            // collection — which EF cannot translate and throws on at runtime. ResolveBackwardStatusTargets
            // fills it after materialisation.
            .Ignore(dest => dest.BackwardStatusTargets)
            .Map(dest => dest.CanBeDeleted, Project.IsDeletable)
            .Map(dest => dest.HasClosedParent, Project.HasClosedParent)
            .Map(dest => dest.ExpenditureCategory, src => SimpleNavigationDto.Create(src.ExpenditureCategory!.Id, src.ExpenditureCategory.Name))
            .Map(dest => dest.Start, src => src.DateRange != null ? src.DateRange.Start : (LocalDate?)null)
            .Map(dest => dest.End, src => src.DateRange != null ? src.DateRange.End : (LocalDate?)null)
            .Map(dest => dest.Portfolio, src => NavigationDto.Create(src.Portfolio!.Id, src.Portfolio.Key, src.Portfolio.Name))
            .Map(dest => dest.Program, src => src.Program != null ? NavigationDto.Create(src.Program.Id, src.Program.Key, src.Program.Name) : null)
            .Map(dest => dest.ProjectSponsors, src => src.Roles.Where(r => r.Role == ProjectRole.Sponsor).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectOwners, src => src.Roles.Where(r => r.Role == ProjectRole.Owner).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectManagers, src => src.Roles.Where(r => r.Role == ProjectRole.Manager).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectMembers, src => src.Roles.Where(r => r.Role == ProjectRole.Member).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.StrategicThemes, src => src.StrategicThemeTags.Select(x => NavigationDto.Create(x.StrategicTheme!.Id, x.StrategicTheme.Key, x.StrategicTheme.Name)).ToList())
            .Map(dest => dest.StrategicInitiatives, src => src.StrategicInitiativeProjects.Select(x => NavigationDto.Create(x.StrategicInitiative!.Id, x.StrategicInitiative.Key, x.StrategicInitiative.Name)).ToList())
            .Map(dest => dest.ProjectLifecycle, src => src.ProjectLifecycle != null ? DescriptiveNavigationDto.Create(src.ProjectLifecycle.Id, src.ProjectLifecycle.Key, src.ProjectLifecycle.Name, src.ProjectLifecycle.Description) : null)
            .Map(dest => dest.Stages, src => src.Stages.OrderBy(p => p.Order))
            .Map(dest => dest.HealthCheck, src => src.HealthChecks
                .Where(h => !h.IsDeleted && h.Expiration > now)
                .Select(h => new ProjectHealthCheckDto
                {
                    Id = h.Id,
                    Status = SimpleNavigationDto.FromEnum(h.Status),
                    ReportedBy = NavigationDto.Create(h.ReportedBy.Id, h.ReportedBy.Key, h.ReportedBy.Name.DisplayName),
                    ReportedOn = h.ReportedOn,
                    Expiration = h.Expiration,
                    Note = h.Note
                })
                .FirstOrDefault())
            // Project-level roles only; the parent portfolio/program check is a second pass in
            // GetProjectQuery. The administrator grant satisfies it here so that pass can be skipped.
            .Map(dest => dest.CanManageProject, src => isPpmAdministrator || (employeeId.HasValue &&
                src.Roles.Any(r => r.EmployeeId == employeeId.Value &&
                    (r.Role == ProjectRole.Owner || r.Role == ProjectRole.Manager))))
            .Map(dest => dest.PortfolioScoringModel, src => src.Portfolio!.ScoringModelFamily == null
                ? null
                : NavigationDto.Create(src.Portfolio.ScoringModelFamily.Id, src.Portfolio.ScoringModelFamily.Key, src.Portfolio.ScoringModelFamily.Name))
            .Map(dest => dest.CurrentScore, src => src.CurrentScore == null ? null : new ScoreSummaryDto
            {
                Value = src.CurrentScore.Value,
                ScoredOn = src.CurrentScore.ScoredOn,
                ScoringModelId = src.CurrentScore.ScoringModelId,
                ScoredBy = src.CurrentScore.ScoredBy == null
                    ? null
                    : EmployeeNavigationDto.From(src.CurrentScore.ScoredBy),
                ScoringModelName = src.CurrentScore.ScoringModelName,
                ScoringModelVersion = src.Portfolio!.ScoringModelFamily == null
                    ? null
                    : src.Portfolio.ScoringModelFamily.Versions
                        .Where(v => v.Id == src.CurrentScore.ScoringModelId)
                        .Select(v => (int?)v.Version)
                        .FirstOrDefault(),
                NeedsRescore = src.Portfolio!.ScoringModelFamily != null
                    && !src.Portfolio.ScoringModelFamily.Versions.Any(v =>
                        v.Id == src.CurrentScore.ScoringModelId && v.State == ScoringModelVersionState.Active),
            });

        return cfg;
    }
}
