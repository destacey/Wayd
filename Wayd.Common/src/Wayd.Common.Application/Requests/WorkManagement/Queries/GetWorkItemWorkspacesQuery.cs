namespace Wayd.Common.Application.Requests.WorkManagement.Queries;

/// <summary>
/// Returns the workspace holding each of the given work items, among <paramref name="WorkspaceIds"/>, by
/// the item's external id. Items none of them holds are left out.
/// </summary>
/// <param name="WorkspaceIds">
/// The workspaces to look in: one connection's, so a revision is never stored in another connection's
/// workspace under this connection's identity mappings.
/// </param>
/// <param name="ExternalWorkItemIds">The items' ids in the external system those workspaces sync.</param>
public sealed record GetWorkItemWorkspacesQuery(IReadOnlyCollection<Guid> WorkspaceIds, IReadOnlyCollection<int> ExternalWorkItemIds) : IQuery<Result<IReadOnlyDictionary<int, Guid>>>;

/// <summary>Requires both id lists, which may be empty.</summary>
public sealed class GetWorkItemWorkspacesQueryValidator : CustomValidator<GetWorkItemWorkspacesQuery>
{
    /// <summary>Declares the rules.</summary>
    public GetWorkItemWorkspacesQueryValidator()
    {
        RuleFor(q => q.WorkspaceIds)
            .NotNull();

        RuleFor(q => q.ExternalWorkItemIds)
            .NotNull();
    }
}
