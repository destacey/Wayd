using Wayd.Common.Application.Models;
using Wayd.StrategicManagement.Domain.Enums;

namespace Wayd.StrategicManagement.Application.Strategies.Queries;

public sealed record GetStrategyStatusesQuery : IQuery<List<StrategyStatusDto>> { }

public sealed class GetStrategyStatusesQueryHandler : IQueryHandler<GetStrategyStatusesQuery, List<StrategyStatusDto>>
{
    public Task<List<StrategyStatusDto>> Handle(GetStrategyStatusesQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult(CommonEnumDto<StrategyStatus>.GetValues<StrategyStatusDto>());
    }
}

/// <summary>A status a strategy can have: Draft, Active, Completed or Archived. Returned by the strategy statuses lookup.</summary>
public sealed record StrategyStatusDto : CommonEnumDto<StrategyStatus> { }