using Wayd.Common.Application.Models;
using Wayd.StrategicManagement.Domain.Enums;

namespace Wayd.StrategicManagement.Application.Visions.Queries;

public sealed record GetVisionStatesQuery : IQuery<List<VisionStateDto>> { }

public sealed class GetVisionStatesQueryHandler : IQueryHandler<GetVisionStatesQuery, List<VisionStateDto>>
{
    public Task<List<VisionStateDto>> Handle(GetVisionStatesQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult(CommonEnumDto<VisionState>.GetValues<VisionStateDto>());
    }
}

/// <summary>A lifecycle state a vision can be in: Proposed, Active or Archived. Returned by the vision states lookup.</summary>
public sealed record VisionStateDto : CommonEnumDto<VisionState> { }