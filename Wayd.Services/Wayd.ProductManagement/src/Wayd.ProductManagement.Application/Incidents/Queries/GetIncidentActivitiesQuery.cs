using System.Linq.Expressions;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events.ProductManagement.Incidents;
using Wayd.Common.Domain.Links;
using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Application.Incidents.Queries;

/// <summary>
/// Retrieves activity history for an incident, newest first.
/// </summary>
public sealed record GetIncidentActivitiesQuery : IQuery<Result<PagedResponse<ActivityLogDto>?>>, IPagedQuery
{
    public GetIncidentActivitiesQuery(IdOrKey idOrKey, PageRequest paging)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<Incident>();
        Paging = paging;
    }

    public Expression<Func<Incident, bool>> IdOrKeyFilter { get; }
    public PageRequest Paging { get; }
}

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetIncidentActivitiesQueryValidator : PagedQueryValidator<GetIncidentActivitiesQuery>;

public sealed class GetIncidentActivitiesQueryHandler(
    IProductManagementDbContext productManagementDbContext,
    IActivityLogReader activityLogReader)
    : IQueryHandler<GetIncidentActivitiesQuery, Result<PagedResponse<ActivityLogDto>?>>
{
    private readonly IProductManagementDbContext _productManagementDbContext = productManagementDbContext;
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public async Task<Result<PagedResponse<ActivityLogDto>?>> Handle(
        GetIncidentActivitiesQuery request, CancellationToken cancellationToken)
    {
        var incidentId = await _productManagementDbContext.Incidents
            .Where(request.IdOrKeyFilter)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (incidentId is null)
        {
            return Result.Success<PagedResponse<ActivityLogDto>?>(null);
        }

        // A change to one of the incident's web links is recorded by the link and again on the incident's timeline.
        var activities = await _activityLogReader.ReadWithoutRepeats(
            incidentId.Value,
            aggregateType: "Incident",
            repeatingEventType: nameof(IncidentTimelineLinkRecordedEvent),
            heldType: nameof(Link),
            request.Paging,
            cancellationToken);

        return Result.Success<PagedResponse<ActivityLogDto>?>(activities);
    }
}
