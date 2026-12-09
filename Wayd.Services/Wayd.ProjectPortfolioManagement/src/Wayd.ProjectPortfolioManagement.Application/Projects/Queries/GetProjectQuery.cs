using System.Linq.Expressions;
using Wayd.Common.Application.Models;
using Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;
using Wayd.ProjectPortfolioManagement.Application.Projects.Models;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Queries;

public sealed record GetProjectQuery : IQuery<ProjectDetailsDto?>
{
    public GetProjectQuery(ProjectIdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<Project>();
    }

    public Expression<Func<Project, bool>> IdOrKeyFilter { get; }
}

public sealed class GetProjectQueryHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentPrincipal currentPrincipal)
    : IQueryHandler<GetProjectQuery, ProjectDetailsDto?>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    public async Task<ProjectDetailsDto?> Handle(GetProjectQuery request, CancellationToken cancellationToken)
    {
        var now = _dateTimeProvider.Now;
        // The domain-wide administrator grant substitutes for membership, so it satisfies the hint outright
        // and lets both the projection clause and the ancestor lookup below short-circuit.
        var (employeeId, isPpmAdministrator) = await _currentPrincipal.ResolveManagementHint(cancellationToken);

        var cfg = ProjectDetailsDto.CreateTypeAdapterConfig(now, employeeId, isPpmAdministrator);

        var dto = await _ppmDbContext.Projects
            .Where(request.IdOrKeyFilter)
            .ProjectToType<ProjectDetailsDto>(cfg)
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return null;

        // Derived after the projection: the target list cannot be built in SQL.
        dto.ResolveBackwardStatusTargets();

        // The projection checked project-level roles; look at the portfolio and program only when that
        // came back false. dto.Id is already resolved, so no second key-to-id lookup.
        if (!dto.CanManageProject && employeeId.HasValue)
        {
            var projectId = dto.Id;
            dto.CanManageProject = await _ppmDbContext.Projects
                .Where(p => p.Id == projectId)
                .AnyAsync(p =>
                    p.Portfolio!.Roles.Any(r =>
                        r.EmployeeId == employeeId.Value &&
                        (r.Role == ProjectPortfolioRole.Owner || r.Role == ProjectPortfolioRole.Manager)) ||
                    (p.Program != null && p.Program.Roles.Any(r =>
                        r.EmployeeId == employeeId.Value &&
                        (r.Role == ProgramRole.Owner || r.Role == ProgramRole.Manager))),
                    cancellationToken);
        }

        return dto;
    }
}
