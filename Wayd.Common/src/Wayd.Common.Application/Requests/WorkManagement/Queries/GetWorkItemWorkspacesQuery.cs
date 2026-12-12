namespace Wayd.Common.Application.Requests.WorkManagement.Queries;

/// <summary>
/// Returns the workspace holding each of the given work items, among the workspaces of one external
/// system, by the item's external id. Items Wayd does not hold are left out.
/// </summary>
/// <param name="SystemId">The external system's id, such as an Azure DevOps organization's.</param>
/// <param name="ExternalWorkItemIds">The items' ids in that system.</param>
public sealed record GetWorkItemWorkspacesQuery(string SystemId, IReadOnlyCollection<int> ExternalWorkItemIds) : IQuery<Result<IReadOnlyDictionary<int, Guid>>>;

public sealed class GetWorkItemWorkspacesQueryValidator : CustomValidator<GetWorkItemWorkspacesQuery>
{
    public GetWorkItemWorkspacesQueryValidator()
    {
        RuleFor(q => q.SystemId)
            .NotEmpty();

        RuleFor(q => q.ExternalWorkItemIds)
            .NotNull();
    }
}
