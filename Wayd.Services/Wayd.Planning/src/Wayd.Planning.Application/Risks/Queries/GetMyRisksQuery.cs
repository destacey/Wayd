using Wayd.Planning.Application.Risks.Dtos;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Planning.Application.Risks.Queries;

public sealed record GetMyRisksQuery() : IQuery<IReadOnlyList<RiskListDto>>;

public sealed class GetMyRisksQueryHandler : IQueryHandler<GetMyRisksQuery, IReadOnlyList<RiskListDto>>
{
    private readonly IPlanningDbContext _planningDbContext;
    private readonly ICurrentPrincipal _currentPrincipal;

    public GetMyRisksQueryHandler(IPlanningDbContext planningDbContext, ICurrentPrincipal currentPrincipal)
    {
        _planningDbContext = planningDbContext;
        _currentPrincipal = currentPrincipal;
    }

    public async Task<IReadOnlyList<RiskListDto>> Handle(GetMyRisksQuery request, CancellationToken cancellationToken)
    {
        // Resolved, not read from the token claim (a sign-in snapshot), so a user linked mid-session sees their
        // risks at once. An unlinked account can have nothing assigned, so it gets an empty list.
        var employeeId = await _currentPrincipal.GetEmployeeId(cancellationToken);
        if (employeeId is null)
            return [];

        return await _planningDbContext.Risks
            .Where(r => r.Status == RiskStatus.Open && r.AssigneeId == employeeId)
            .OrderBy(r => r.Key)
            .ProjectToType<RiskListDto>()
            .ToListAsync(cancellationToken);
    }
}
