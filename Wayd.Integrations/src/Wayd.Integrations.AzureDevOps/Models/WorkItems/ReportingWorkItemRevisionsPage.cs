namespace Wayd.Integrations.AzureDevOps.Models.WorkItems;

/// <summary>
/// One page of the reporting revisions API, with how long to wait before asking for the next one.
/// </summary>
/// <param name="Batch">The page's revisions and the continuation token for the next page.</param>
/// <param name="PauseBeforeNextPage">
/// Zero unless Azure DevOps reported the identity near its rate limit (see <c>RateLimitPause</c>).
/// </param>
internal sealed record ReportingWorkItemRevisionsPage(
    BatchResponse<ReportingWorkItemRevisionResponse> Batch,
    TimeSpan PauseBeforeNextPage);
