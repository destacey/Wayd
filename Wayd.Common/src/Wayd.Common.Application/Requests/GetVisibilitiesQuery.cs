using Wayd.Common.Domain.Enums;

namespace Wayd.Common.Application.Requests;

public sealed record GetVisibilitiesQuery : IQuery<List<VisibilityDto>> { }

public sealed class GetVisibilitiesQueryHandler : IQueryHandler<GetVisibilitiesQuery, List<VisibilityDto>>
{
    public Task<List<VisibilityDto>> Handle(GetVisibilitiesQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult(CommonEnumDto.GetValues<Visibility, VisibilityDto>());
    }
}

/// <summary>
/// A visibility option for a record: 1 Public, visible to all users, or 2 Private, visible only to specific users.
/// </summary>
public sealed record VisibilityDto : CommonEnumDto { }