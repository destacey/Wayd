using Wayd.Common.Application.Interfaces.ExternalWork;

namespace Wayd.Common.Application.Models;

/// <summary>
/// One page of an organization's work item revisions, every project's and every type's, from the
/// Azure DevOps reporting revisions API.
/// </summary>
/// <param name="Revisions">The page's revisions, in the order Azure DevOps returned them.</param>
/// <param name="ContinuationToken">
/// Where the next page starts. Azure DevOps returns one on the last page too, so a later read
/// resumes with only the revisions made since; null when it returned none.
/// </param>
/// <param name="IsLastBatch">Whether Azure DevOps has no more revisions to return for now.</param>
public sealed record AzureDevOpsOrganizationRevisionsBatch(
    IReadOnlyList<AzureDevOpsProjectRevision> Revisions,
    string? ContinuationToken,
    bool IsLastBatch);

/// <summary>A work item revision with the project it was made in.</summary>
/// <param name="Revision">The revision.</param>
/// <param name="ProjectName">
/// The name of the project the item was in at this revision (<c>System.TeamProject</c>); null when
/// Azure DevOps did not return it.
/// </param>
public sealed record AzureDevOpsProjectRevision(
    IExternalWorkItemRevision Revision,
    string? ProjectName);
