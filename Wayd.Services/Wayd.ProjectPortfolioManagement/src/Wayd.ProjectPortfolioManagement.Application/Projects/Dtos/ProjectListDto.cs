using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project as a row in the project list.</summary>
public sealed record ProjectListDto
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
    /// The current status of the project.
    /// </summary>
    public required LifecycleNavigationDto Status { get; set; }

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
    /// The members of the project.
    /// </summary>
    public required List<EmployeeNavigationDto> ProjectMembers { get; set; } = [];

    /// <summary>
    /// The strategic themes associated with this project.
    /// </summary>
    public required List<NavigationDto> StrategicThemes { get; set; } = [];

    /// <summary>
    /// The project lifecycle assigned to this project.
    /// </summary>
    public NavigationDto? ProjectLifecycle { get; set; }

    /// <summary>
    /// The project stages, ordered by display order.
    /// </summary>
    public List<ProjectStageListDto> Stages { get; set; } = [];

    /// <summary>
    /// The current (non-expired) health check for this project, or null if none exists.
    /// </summary>
    public ProjectHealthCheckSummaryDto? HealthCheck { get; set; }

    /// <summary>
    /// The denormalised summary of the project's most recent score, or null if it has not been scored.
    /// </summary>
    public ScoreSummaryDto? CurrentScore { get; set; }

    /// <summary>
    /// The project's fractional rank sort key within its portfolio: an opaque value, not the displayed
    /// position. Every project is ranked, so this is always set. Sort ascending to order projects by rank;
    /// not for display.
    /// </summary>
    /// <remarks>
    /// The same value as the domain <c>Project.Rank</c>; the client uses it to order the ranking board and
    /// drive reorder logic.
    /// </remarks>
    public double Rank { get; set; }

    /// <summary>
    /// The project's 1-based display position within its portfolio's ranking, derived at read time
    /// from <c>rank</c>. Null only when the result is not scoped to a single portfolio (a
    /// cross-portfolio position would be meaningless).
    /// </summary>
    public int? Position { get; set; }

    /// <summary>
    /// Whether the current user can manage this project (record health checks, scores, etc.). True when
    /// the user is an Owner or Manager of the project, its portfolio, or its program, or holds the
    /// domain-wide PPM administrator grant. Sponsors and project Members are excluded.
    /// </summary>
    public bool CanManageProject { get; set; }

    /// <summary>
    /// Creates a TypeAdapterConfig that maps Project to ProjectListDto for <c>ProjectToType</c>, filtering
    /// health checks against <paramref name="now"/> as a captured constant and computing the
    /// <see cref="CanManageProject"/> hint.
    /// </summary>
    /// <param name="now">The current time, used to filter expired health checks.</param>
    /// <param name="employeeId">The current user's linked employee, or null when unauthenticated.</param>
    /// <param name="isPpmAdministrator">
    /// Whether the current user holds the domain-wide PPM administrator grant, which substitutes for role
    /// membership. Must mirror the aggregate's rule — if this hint says false where the domain would allow
    /// the action, the UI hides controls the server would accept.
    /// </param>
    public static TypeAdapterConfig CreateTypeAdapterConfig(Instant now, Guid? employeeId, bool isPpmAdministrator = false)
    {
        var config = new TypeAdapterConfig();

        ProjectStageListDto.RegisterMapping(config);

        config.NewConfig<Project, ProjectListDto>()
            .Map(dest => dest.Key, src => src.Key.Value)
            .Map(dest => dest.Status, src => LifecycleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.Start, src => src.DateRange != null ? src.DateRange.Start : (LocalDate?)null)
            .Map(dest => dest.End, src => src.DateRange != null ? src.DateRange.End : (LocalDate?)null)
            .Map(dest => dest.Portfolio, src => NavigationDto.Create(src.Portfolio!.Id, src.Portfolio.Key, src.Portfolio.Name))
            .Map(dest => dest.Program, src => src.Program != null ? NavigationDto.Create(src.Program.Id, src.Program.Key, src.Program.Name) : null)
            .Map(dest => dest.ProjectSponsors, src => src.Roles.Where(r => r.Role == ProjectRole.Sponsor).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectOwners, src => src.Roles.Where(r => r.Role == ProjectRole.Owner).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectManagers, src => src.Roles.Where(r => r.Role == ProjectRole.Manager).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.ProjectMembers, src => src.Roles.Where(r => r.Role == ProjectRole.Member).Select(x => EmployeeNavigationDto.From(x.Employee!)).ToList())
            .Map(dest => dest.StrategicThemes, src => src.StrategicThemeTags.Select(x => NavigationDto.Create(x.StrategicTheme!.Id, x.StrategicTheme.Key, x.StrategicTheme.Name)).ToList())
            .Map(dest => dest.ProjectLifecycle, src => src.ProjectLifecycle != null ? NavigationDto.Create(src.ProjectLifecycle.Id, src.ProjectLifecycle.Key, src.ProjectLifecycle.Name) : null)
            .Map(dest => dest.Stages, src => src.Stages.OrderBy(p => p.Order))
            .Map(dest => dest.HealthCheck, src => src.HealthChecks
                .Where(h => !h.IsDeleted && h.Expiration > now)
                .Select(h => new ProjectHealthCheckSummaryDto
                {
                    Id = h.Id,
                    Status = SimpleNavigationDto.FromEnum(h.Status),
                    Expiration = h.Expiration,
                })
                .FirstOrDefault())
            // ScoredBy resolves through the owned navigation so the name is always current (not frozen).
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
            })
            .Ignore(dest => dest.Position!)
            // Single-pass authorization for the grid: the PPM administrator grant, or Owner/Manager on the
            // project, its portfolio, or its program. Evaluated inline as SQL subqueries (no per-row second
            // pass). Mirrors Project.CanManageProject — the two must agree or the UI and server disagree.
            .Map(dest => dest.CanManageProject, src => isPpmAdministrator || (employeeId.HasValue && (
                src.Roles.Any(r => r.EmployeeId == employeeId.Value &&
                    (r.Role == ProjectRole.Owner || r.Role == ProjectRole.Manager)) ||
                src.Portfolio!.Roles.Any(r => r.EmployeeId == employeeId.Value &&
                    (r.Role == ProjectPortfolioRole.Owner || r.Role == ProjectPortfolioRole.Manager)) ||
                (src.Program != null && src.Program.Roles.Any(r => r.EmployeeId == employeeId.Value &&
                    (r.Role == ProgramRole.Owner || r.Role == ProgramRole.Manager))))));

        return config;
    }
}
