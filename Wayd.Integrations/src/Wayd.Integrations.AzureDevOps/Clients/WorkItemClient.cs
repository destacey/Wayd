using System.Runtime.CompilerServices;
using Ardalis.GuardClauses;
using Wayd.Common.Extensions;
using Wayd.Integrations.AzureDevOps.Extensions;
using Wayd.Integrations.AzureDevOps.Models;
using Wayd.Integrations.AzureDevOps.Models.WorkItems;
using RestSharp;

namespace Wayd.Integrations.AzureDevOps.Clients;

internal sealed class WorkItemClient : BaseClient
{
    // The most ids the workitemsbatch API takes in one call.
    private const int MaxWorkItemsPerBatch = 200;

    /// <summary>
    /// The most revisions one page of the reporting revisions API is asked for (<c>$maxPageSize</c>).
    /// 1000 is the most Azure DevOps returns: a larger request is answered with 1000, and with the
    /// parameter left out it returns 200. Measured against a live organization (#999), a page of 1000
    /// reads about 40% more revisions a second than a page of 200 and needs a fifth of the calls,
    /// which leaves more of the organization's rate limit for the rest of the sync.
    /// </summary>
    internal const int RevisionsPageSize = 1000;

    private readonly TimeProvider _timeProvider;

    internal WorkItemClient(HttpClient httpClient, string organizationUrl, string token, string apiVersion, TimeProvider timeProvider)
        : base(httpClient, organizationUrl, token, apiVersion)
    {
        _timeProvider = timeProvider;
    }

    internal Task<WorkItemIdQuery> GetWorkItemIds(string projectName, DateTime lastChangedDate, string[] workItemTypes, bool excludeWorkItemTypes, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(projectName, nameof(projectName));

        return QueryWorkItemIds(
            startingId => CreateWiqlQueryForSync(projectName, lastChangedDate, workItemTypes, startingId, excludeWorkItemTypes),
            $"project {projectName}",
            cancellationToken);
    }

    /// <summary>
    /// The ids of the organization's work items changed after <paramref name="changedSince"/> that
    /// are in none of <paramref name="projectNames"/>.
    /// </summary>
    internal async Task<int[]> GetWorkItemIdsChangedOutsideProjects(string[] projectNames, DateTime changedSince, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrEmpty(projectNames, nameof(projectNames));

        var query = await QueryWorkItemIds(
            startingId => CreateWiqlQueryOutsideProjects(projectNames, changedSince, startingId),
            "work items outside the synced projects",
            cancellationToken).ConfigureAwait(false);

        return query.Ids;
    }

    /// <summary>
    /// Each work item's current project, read across the organization. An id Azure DevOps returns
    /// nothing for is left out: the item was destroyed, is in a recycle bin, or the token cannot read it.
    /// </summary>
    internal async Task<Dictionary<int, string>> GetWorkItemProjects(int[] workItemIds, CancellationToken cancellationToken)
    {
        string[] fields = ["System.Id", "System.TeamProject"];

        var projects = new Dictionary<int, string>(workItemIds.Length);
        foreach (var batch in workItemIds.Distinct().Batch(MaxWorkItemsPerBatch))
        {
            // The organization-level route: the items are looked up wherever they are now.
            var request = new RestRequest("/_apis/wit/workitemsbatch", Method.Post);
            SetupRequest(request);
            request.AddJsonBody(WorkItemsBatchRequest.Create(batch, fields));

            var response = await ExecuteAsync<ListResponse<WorkItemProjectResponse?>>(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessful)
                throw new AzureDevOpsResponseException($"Error getting the projects of work items from Azure DevOps: {response.GetErrorText()}");
            if (response.Data is null)
                throw new AzureDevOpsResponseException("Successful response, but no work item data returned when getting the projects of work items from Azure DevOps");

            // Under errorPolicy=omit Azure DevOps answers one entry per id asked for, null for an id it
            // cannot return. Callers remove the items left out, so anything else is refused, not read
            // as items that are gone.
            if (response.Data.Value.Count != batch.Count)
                throw new AzureDevOpsResponseException($"Error getting the projects of work items from Azure DevOps: {batch.Count} work items were asked for and {response.Data.Value.Count} entries returned");

            foreach (var workItem in response.Data.Value)
            {
                if (workItem is null)
                    continue;
                if (string.IsNullOrEmpty(workItem.Fields?.TeamProject))
                    throw new AzureDevOpsResponseException($"Error getting the projects of work items from Azure DevOps: work item {workItem.Id} was returned without its project");

                projects[workItem.Id] = workItem.Fields.TeamProject;
            }
        }

        return projects;
    }

    /// <summary>
    /// Runs a WIQL id query page by page. <paramref name="buildQuery"/> receives the id the next page
    /// starts after, and must order by id and filter on <c>[System.Id] &gt; startingId</c>.
    /// </summary>
    /// <returns>The ids, and when Azure DevOps ran the first page, which every page's results are at least as recent as.</returns>
    private async Task<WorkItemIdQuery> QueryWorkItemIds(Func<int, WiqlRequest> buildQuery, string description, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/_apis/wit/wiql", Method.Post);
        SetupRequest(request);

        int maxResults = 10_000; // this was erroring out with 20_000, even though the API supports up to 20_000
        request.AddQueryParameter("$top", maxResults);
        request.AddQueryParameter("timePrecision", "true");

        int startingId = 0;
        List<int> workItemIds = [];
        DateTimeOffset? asOf = null;
        while (true)
        {
            var wiql = buildQuery(startingId);

            request.AddJsonBody(wiql);

            var response = await ExecuteAsync<WiqlResponse>(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessful)
            {
                throw new AzureDevOpsResponseException($"Error getting work item ids for {description} from Azure DevOps: {response.GetErrorText()}");
            }

            asOf ??= response.Data?.AsOf;

            if (response.Data?.WorkItems is null || response.Data.WorkItems.Count == 0)
            {
                break;
            }

            var ids = response.Data.WorkItems.Select(wi => wi.Id).ToList();
            workItemIds.AddRange(ids);

            if (ids.Count < maxResults)
            {
                break;
            }

            startingId = ids.Last();
            var bodyParameter = request.Parameters.OfType<BodyParameter>().Single();
            request.RemoveParameter(bodyParameter);
        }

        return new WorkItemIdQuery([.. workItemIds.Distinct()], asOf);
    }

    /// <summary>
    /// The work items, one batch of up to 200 per call to Azure DevOps, each read only when the one before it has
    /// been taken. An item deleted since its id was found is left out.
    /// </summary>
    internal async IAsyncEnumerable<List<WorkItemResponse>> GetWorkItems(string projectName, int[] workItemIds, string[] fields, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(projectName, nameof(projectName));

        if (workItemIds.Length == 0)
            yield break;

        var request = new RestRequest($"/{projectName}/_apis/wit/workitemsbatch", Method.Post);
        SetupRequest(request);

        var batches = workItemIds.Distinct().Batch(MaxWorkItemsPerBatch);
        foreach (var batch in batches)
        {
            request.AddJsonBody(WorkItemsBatchRequest.Create(batch, fields));
            var response = await ExecuteAsync<ListResponse<WorkItemResponse>>(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessful)
            {
                throw new AzureDevOpsResponseException($"Error getting work items for project {projectName} from Azure DevOps: {response.GetErrorText()}");
            }
            else if (response.Data is null)
            {
                throw new AzureDevOpsResponseException($"Successful response, but no work item data returned for project {projectName} from Azure DevOps");
            }

            var bodyParameter = request.Parameters.OfType<BodyParameter>().Single();
            request.RemoveParameter(bodyParameter);

            // An empty batch is legitimate under errorPolicy=omit: every id in it was deleted
            // between the WIQL query and this fetch.
            if (response.Data.Value.Count > 0)
                yield return response.Data.Value;
        }
    }

    internal async Task<List<ReportingWorkItemLinkResponse>> GetWorkItemLinkChanges(string projectName, DateTime lastChangedDate, string[] linkTypes, string[] workItemTypes, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(projectName, nameof(projectName));

        var request = new RestRequest($"/{projectName}/_apis/wit/reporting/workitemlinks", Method.Get);
        SetupRequest(request);

        if (linkTypes.Length > 0)
        {
            request.AddQueryParameter("linkTypes", string.Join(",", linkTypes));
        }
        if (workItemTypes.Length > 0)
        {
            request.AddQueryParameter("workItemTypes", string.Join(",", workItemTypes));
        }
        request.AddQueryParameter("startDateTime", lastChangedDate.ToString("o"));

        var workItemLinks = new List<ReportingWorkItemLinkResponse>();
        string? continuationToken = null;

        while (true)
        {
            if (!string.IsNullOrEmpty(continuationToken))
            {
                var existingParameter = request.Parameters.FirstOrDefault(p => p.Name == "continuationToken");
                if (existingParameter != null)
                {
                    request.RemoveParameter(existingParameter);
                }

                request.AddQueryParameter("continuationToken", continuationToken);
            }

            var response = await ExecuteAsync<BatchResponse<ReportingWorkItemLinkResponse>>(request, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessful)
            {
                throw new AzureDevOpsResponseException($"Error getting work item link changes for project {projectName} from Azure DevOps: {response.GetErrorText()}");
            }
            else if (response.Data?.Values is null)
            {
                break;
            }

            workItemLinks.AddRange(response.Data.Values);

            if (response.Data.IsLastBatch)
            {
                break;
            }

            // A non-final batch must advance the watermark token; re-issuing the same request
            // would loop forever on the same page, so treat a stalled token as a protocol error.
            var nextContinuationToken = response.Data.ContinuationToken;
            if (string.IsNullOrEmpty(nextContinuationToken) || nextContinuationToken == continuationToken)
            {
                throw new AzureDevOpsResponseException($"Error getting work item link changes for project {projectName} from Azure DevOps: continuation token did not advance (token: '{nextContinuationToken}').");
            }

            continuationToken = nextContinuationToken;
        }

        return workItemLinks;
    }

    /// <summary>
    /// Reads one page of the project's work item revisions, continuing from
    /// <paramref name="continuationToken"/>, or from the project's first revision when it is null,
    /// with how long to wait before reading the next page.
    /// </summary>
    internal Task<ReportingWorkItemRevisionsPage> GetWorkItemRevisions(string projectName, string? continuationToken, string[] fields, string[] workItemTypes, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(projectName, nameof(projectName));

        return GetReportingRevisions(projectName, continuationToken, startDateTime: null, fields, workItemTypes, cancellationToken);
    }

    /// <summary>
    /// Reads one page of every project's work item revisions, organization-wide, continuing from
    /// <paramref name="continuationToken"/>; without one, from the revisions made at or after
    /// <paramref name="startDateTime"/>, or from the organization's first revision when that is null too.
    /// </summary>
    internal Task<ReportingWorkItemRevisionsPage> GetOrganizationWorkItemRevisions(string? continuationToken, DateTimeOffset? startDateTime, string[] fields, CancellationToken cancellationToken) =>
        GetReportingRevisions(projectName: null, continuationToken, startDateTime, fields, workItemTypes: [], cancellationToken);

    /// <summary>
    /// Reads one page of the reporting revisions stream: one project's when <paramref name="projectName"/>
    /// is given, otherwise the organization's. <paramref name="startDateTime"/> is sent only on a first
    /// page, since a continuation token already carries where the stream stands.
    /// </summary>
    private async Task<ReportingWorkItemRevisionsPage> GetReportingRevisions(string? projectName, string? continuationToken, DateTimeOffset? startDateTime, string[] fields, string[] workItemTypes, CancellationToken cancellationToken)
    {
        var scope = projectName is null ? "the organization" : $"project {projectName}";
        var request = new RestRequest(projectName is null ? "/_apis/wit/reporting/workitemrevisions" : $"/{projectName}/_apis/wit/reporting/workitemrevisions", Method.Get);
        SetupRequest(request);

        request.AddQueryParameter("fields", string.Join(",", fields));
        if (workItemTypes.Length > 0)
        {
            request.AddQueryParameter("types", string.Join(",", workItemTypes));
        }
        // Without it, identity fields arrive as "Name <address>" strings, which carry no identity id to map on.
        request.AddQueryParameter("includeIdentityRef", "true");
        request.AddQueryParameter("$maxPageSize", RevisionsPageSize);
        if (!string.IsNullOrEmpty(continuationToken))
        {
            request.AddQueryParameter("continuationToken", continuationToken);
        }
        else if (startDateTime is { } start)
        {
            request.AddQueryParameter("startDateTime", start.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture));
        }

        var response = await ExecuteAsync<BatchResponse<ReportingWorkItemRevisionResponse>>(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessful)
        {
            throw new AzureDevOpsResponseException($"Error getting work item revisions for {scope} from Azure DevOps: {response.GetErrorText()}");
        }

        var batch = response.Data ?? throw new AzureDevOpsResponseException($"Successful response, but no work item revision data returned for {scope} from Azure DevOps");
        var pause = RateLimitPause.After(
            name => response.Headers?.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value?.ToString(),
            _timeProvider.GetUtcNow());

        return new ReportingWorkItemRevisionsPage(batch, pause);
    }

    /// <summary>
    /// Reads every revision of one work item, whichever projects it was in. Empty when the item no
    /// longer exists.
    /// </summary>
    internal async Task<List<ReportingWorkItemRevisionResponse>> GetRevisionsOfWorkItem(int workItemId, CancellationToken cancellationToken)
    {
        const int pageSize = 200;

        var revisions = new List<ReportingWorkItemRevisionResponse>();
        while (true)
        {
            // The organization-level route: an item's revisions are not scoped to the project it is in now.
            var request = new RestRequest($"/_apis/wit/workItems/{workItemId}/revisions", Method.Get);
            SetupRequest(request);
            request.AddQueryParameter("$top", pageSize);
            request.AddQueryParameter("$skip", revisions.Count);

            var response = await ExecuteAsync<ListResponse<ReportingWorkItemRevisionResponse>>(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return [];
            if (!response.IsSuccessful)
                throw new AzureDevOpsResponseException($"Error getting revisions of work item {workItemId} from Azure DevOps: {response.GetErrorText()}");

            var page = response.Data?.Value ?? [];
            revisions.AddRange(page);

            if (page.Count < pageSize)
                return revisions;
        }
    }

    internal async Task<int[]> GetDeletedWorkItemIds(string projectName, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(projectName, nameof(projectName));

        var request = new RestRequest($"/{projectName}/_apis/wit/recyclebin", Method.Get);
        SetupRequest(request);

        var response = await ExecuteAsync<ListResponse<WiqlWorkItemResponse>>(request, cancellationToken).ConfigureAwait(false);

        return response.IsSuccessful
            ? response.Data?.Value.Select(w => w.Id).ToArray() ?? []
            : throw new AzureDevOpsResponseException($"Error getting deleted work item ids for project {projectName} from Azure DevOps: {response.GetErrorText()}");
    }

    private static WiqlRequest CreateWiqlQueryForSync(string project, DateTime dateTime, string[] workItemTypes, int startingId, bool excludeWorkItemTypes)
    {
        var workItemTypesFilter = "";
        if (workItemTypes.Length > 0)
        {
            var typeOperator = excludeWorkItemTypes ? "NOT IN" : "IN";
            workItemTypesFilter = $"AND [System.WorkItemType] {typeOperator} ({string.Join(",", workItemTypes.Select(t => $"'{EscapeWiqlLiteral(t)}'"))})";
        }
        return new()
        {
            Query = $"SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] = '{EscapeWiqlLiteral(project)}' AND [System.Id] > {startingId} AND [System.ChangedDate] > '{FormatWiqlDate(dateTime)}' {workItemTypesFilter} ORDER BY [System.Id] Asc"
        };
    }

    internal static WiqlRequest CreateWiqlQueryOutsideProjects(string[] projectNames, DateTime changedSince, int startingId)
    {
        var projects = string.Join(",", projectNames.Select(p => $"'{EscapeWiqlLiteral(p)}'"));
        return new()
        {
            Query = $"SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] NOT IN ({projects}) AND [System.Id] > {startingId} AND [System.ChangedDate] > '{FormatWiqlDate(changedSince)}' ORDER BY [System.Id] Asc"
        };
    }

    // Invariant: an unquoted ':' in a format string becomes the current culture's time separator.
    private static string FormatWiqlDate(DateTime value) =>
        value.ToString("yyyy-MM-dd'T'HH':'mm':'ss'Z'", System.Globalization.CultureInfo.InvariantCulture);

    // WIQL string literals escape embedded single quotes by doubling them.
    private static string EscapeWiqlLiteral(string value) => value.Replace("'", "''");
}
