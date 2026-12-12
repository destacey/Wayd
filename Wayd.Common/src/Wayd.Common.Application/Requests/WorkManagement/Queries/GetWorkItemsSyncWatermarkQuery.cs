namespace Wayd.Common.Application.Requests.WorkManagement.Queries;

/// <summary>
/// Returns the change time a managed workspace's differential item sync reads after: the point its last
/// fully successful item sync reached, or, for a workspace no such sync has recorded one for, the newest change
/// among the items it holds from the source. Null when neither exists, and the workspace is read from the start.
/// </summary>
/// <param name="WorkspaceId">The workspace.</param>
public sealed record GetWorkItemsSyncWatermarkQuery(Guid WorkspaceId) : IQuery<Result<Instant?>>;

/// <summary>Requires the workspace.</summary>
public sealed class GetWorkItemsSyncWatermarkQueryValidator : CustomValidator<GetWorkItemsSyncWatermarkQuery>
{
    public GetWorkItemsSyncWatermarkQueryValidator()
    {
        RuleFor(q => q.WorkspaceId)
            .NotEmpty();
    }
}
