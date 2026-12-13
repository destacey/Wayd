using System.Runtime.CompilerServices;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain;
using Wayd.Integrations.AzureDevOps.Clients;
using Wayd.Integrations.AzureDevOps.Models;
using Wayd.Integrations.AzureDevOps.Models.WorkItems;

namespace Wayd.Integrations.AzureDevOps.Services;

internal sealed class WorkItemService(HttpClient httpClient, string organizationUrl, string token, string apiVersion, TimeProvider timeProvider, ILogger<WorkItemService> logger)
{
    private readonly WorkItemClient _workItemClient = new(httpClient, organizationUrl, token, apiVersion, timeProvider);
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<WorkItemService> _logger = logger;

    /// <summary>The fields the item sync reads.</summary>
    // TODO: make this configurable
    private static readonly string[] _workItemFields =
    [
        "System.CreatedDate",
        "System.CreatedBy",
        "System.ChangedDate",
        "System.ChangedBy",
        "System.State",
        "System.Title",
        "System.WorkItemType",

        "System.Parent",
        "System.AreaId",
        "System.AssignedTo",
        "System.IterationId",
        "Microsoft.VSTS.Common.Priority",
        "Microsoft.VSTS.Common.StackRank",
        // Each process uses its own estimate field (Agile StoryPoints, Scrum Effort, CMMI Size),
        // and an item can hold several. A field the type doesn't carry is simply absent.
        "Microsoft.VSTS.Scheduling.StoryPoints",
        "Microsoft.VSTS.Scheduling.Effort",
        "Microsoft.VSTS.Scheduling.Size",
        "Microsoft.VSTS.Common.ActivatedDate",
        "Microsoft.VSTS.Common.ClosedDate",
        "System.Tags",
        // Rich text. Naming fields leaves the response's multilineFieldsFormat empty, so each
        // value's format is guessed from its content (WorkItemResponse.FormatOf).
        WorkItemRichTextFields.Description,
        WorkItemRichTextFields.AcceptanceCriteria,
        WorkItemRichTextFields.ReproSteps,
    ];

    /// <summary>
    /// The project's work items of <paramref name="workItemTypes"/> changed after <paramref name="lastChangedDate"/>,
    /// with when Azure DevOps ran the query that found them.
    /// </summary>
    /// <remarks>
    /// Only the id query runs here, so its failure is this result's. The items are read a batch at a time as the
    /// caller takes them; a batch Azure DevOps refuses throws from the enumeration.
    /// </remarks>
    public async Task<Result<WorkItemsRead>> GetWorkItems(string projectName, DateTime lastChangedDate, string[] workItemTypes, CancellationToken cancellationToken)
    {
        try
        {
            var idQuery = await _workItemClient.GetWorkItemIds(projectName, lastChangedDate, workItemTypes, excludeWorkItemTypes: false, cancellationToken).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{WorkItemIdCount} work item ids found for project {Project}", idQuery.Ids.Length, projectName);

            return new WorkItemsRead(idQuery.Ids.Length, idQuery.AsOf, ReadBatches(projectName, idQuery.Ids, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            // A genuine cancellation (caller's token fired) is not a sync failure — let it
            // propagate so the caller's cancellation handling (e.g. marking a sync run
            // cancelled rather than partially failed) actually runs.
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting work items for project {Project} from Azure DevOps", projectName);
            return Result.Failure<WorkItemsRead>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting work items for project {Project} from Azure DevOps", projectName);
            return Result.Failure<WorkItemsRead>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Reads the items a batch at a time, converting each batch's rich text to Markdown before handing it on, so
    /// no more than one batch's raw HTML is held.
    /// </summary>
    private async IAsyncEnumerable<List<WorkItemResponse>> ReadBatches(string projectName, int[] workItemIds, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var batch in _workItemClient.GetWorkItems(projectName, workItemIds, _workItemFields, cancellationToken).ConfigureAwait(false))
        {
            foreach (var workItem in batch)
            {
                workItem.ConvertRichTextToMarkdown((field, cause) => _logger.LogWarning(
                    "The {Field} of work item {WorkItemId} in project {Project} could not be converted to Markdown and was kept as plain text ({Reason}).",
                    field, workItem.Id, projectName, cause.GetType().Name));
            }

            yield return batch;
        }
    }

    /// <summary>The work items a sync reads, and when Azure DevOps ran the query that found them.</summary>
    /// <param name="Count">How many items the query found. A batch leaves out any deleted since.</param>
    /// <param name="AsOf">When the id query ran; null when Azure DevOps did not say.</param>
    /// <param name="Batches">The items, a batch at a time, their rich text already converted.</param>
    internal sealed record WorkItemsRead(int Count, DateTimeOffset? AsOf, IAsyncEnumerable<List<WorkItemResponse>> Batches);

    public async Task<Result<List<ReportingWorkItemLinkResponse>>> GetParentLinkChanges(string projectName, DateTime lastChangedDate, string[] workItemTypes, CancellationToken cancellationToken)
    {
        try
        {
            string[] linkTypes = ["System.LinkTypes.Hierarchy"];

            var links = await _workItemClient.GetWorkItemLinkChanges(projectName, lastChangedDate, linkTypes, workItemTypes, cancellationToken).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{LinkCount} parent link changes found for project {Project}", links.Count, projectName);

            return Result.Success(links);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting parent link changes for project {Project} from Azure DevOps", projectName);
            return Result.Failure<List<ReportingWorkItemLinkResponse>>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting parent link changes for project {Project} from Azure DevOps", projectName);
            return Result.Failure<List<ReportingWorkItemLinkResponse>>(ErrorMessages.UnexpectedInRun);
        }
    }

    public async Task<Result<List<ReportingWorkItemLinkResponse>>> GetDependencyLinkChanges(string projectName, DateTime lastChangedDate, string[] workItemTypes, CancellationToken cancellationToken)
    {
        try
        {
            string[] linkTypes = ["System.LinkTypes.Dependency"];

            var links = await _workItemClient.GetWorkItemLinkChanges(projectName, lastChangedDate, linkTypes, workItemTypes, cancellationToken).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{LinkCount} dependency link changes found for project {Project}", links.Count, projectName);

            return Result.Success(links);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting dependency link changes for project {Project} from Azure DevOps", projectName);
            return Result.Failure<List<ReportingWorkItemLinkResponse>>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting dependency link changes for project {Project} from Azure DevOps", projectName);
            return Result.Failure<List<ReportingWorkItemLinkResponse>>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>The fields Wayd keeps history for, plus those that place a revision.</summary>
    private static readonly string[] _revisionFields =
    [
        "System.Id",
        "System.Rev",
        "System.ChangedDate",
        "System.WorkItemType",
        "System.State",
        "System.IterationId",
        "System.AssignedTo",
        "Microsoft.VSTS.Scheduling.StoryPoints",
        "Microsoft.VSTS.Scheduling.Effort",
        "Microsoft.VSTS.Scheduling.Size",
    ];

    /// <summary>
    /// <see cref="_revisionFields"/> plus the project each revision was made in, which the
    /// organization-wide read needs to tell projects apart.
    /// </summary>
    private static readonly string[] _organizationRevisionFields = [.. _revisionFields, "System.TeamProject"];

    /// <summary>
    /// Reads one page of the project's work item revisions. When Azure DevOps reports the identity near
    /// its rate limit, waits before returning, the last page included, so the caller's next request,
    /// whether the next page or another project's read, does not push it over.
    /// </summary>
    public Task<Result<BatchResponse<ReportingWorkItemRevisionResponse>>> GetWorkItemRevisions(string projectName, string? continuationToken, string[] workItemTypes, CancellationToken cancellationToken) =>
        ReadRevisionsPage(
            $"project {projectName}",
            () => _workItemClient.GetWorkItemRevisions(projectName, continuationToken, _revisionFields, workItemTypes, cancellationToken),
            cancellationToken);

    /// <summary>
    /// Reads one page of every project's work item revisions, of every type, with the project each was
    /// made in. Starts from <paramref name="continuationToken"/>; without one, from the revisions made at
    /// or after <paramref name="startDateTime"/>, or from the first when that is null too. Waits before
    /// returning as <see cref="GetWorkItemRevisions"/> does.
    /// </summary>
    public Task<Result<BatchResponse<ReportingWorkItemRevisionResponse>>> GetOrganizationWorkItemRevisions(string? continuationToken, DateTimeOffset? startDateTime, CancellationToken cancellationToken) =>
        ReadRevisionsPage(
            "the organization",
            () => _workItemClient.GetOrganizationWorkItemRevisions(continuationToken, startDateTime, _organizationRevisionFields, cancellationToken),
            cancellationToken);

    /// <summary>
    /// Reads one page through <paramref name="read"/>, waits out any rate-limit pause the response asked
    /// for, and turns a failure into a <see cref="Result"/> naming <paramref name="scope"/>. A cancellation
    /// is rethrown.
    /// </summary>
    private async Task<Result<BatchResponse<ReportingWorkItemRevisionResponse>>> ReadRevisionsPage(string scope, Func<Task<ReportingWorkItemRevisionsPage>> read, CancellationToken cancellationToken)
    {
        try
        {
            var (batch, pause) = await read().ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{RevisionCount} work item revisions found for {Scope}", batch.Values.Count, scope);

            // The last page waits too: the limit is the identity's across the organization, and other
            // requests follow it.
            if (pause > TimeSpan.Zero)
            {
                _logger.LogInformation("Azure DevOps reports the connection near its rate limit; pausing {PauseSeconds:0.#}s after reading work item revisions for {Scope}", pause.TotalSeconds, scope);
                await Task.Delay(pause, _timeProvider, cancellationToken).ConfigureAwait(false);
            }

            return Result.Success(batch);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting work item revisions for {Scope} from Azure DevOps", scope);
            return Result.Failure<BatchResponse<ReportingWorkItemRevisionResponse>>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting work item revisions for {Scope} from Azure DevOps", scope);
            return Result.Failure<BatchResponse<ReportingWorkItemRevisionResponse>>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Reads each item's revisions. An item that fails, after the HTTP client's own retries, is
    /// logged and left out rather than failing the rest: the caller records every item as tried, so
    /// one unreadable item cannot block the others on every sync.
    /// </summary>
    public async Task<Result<List<ReportingWorkItemRevisionResponse>>> GetRevisionsOfWorkItems(IReadOnlyCollection<int> workItemIds, CancellationToken cancellationToken)
    {
        var revisions = new List<ReportingWorkItemRevisionResponse>();
        foreach (var workItemId in workItemIds)
        {
            try
            {
                revisions.AddRange(await _workItemClient.GetRevisionsOfWorkItem(workItemId, cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping the revisions of work item {WorkItemId}: Azure DevOps did not return them", workItemId);
            }
        }

        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("{RevisionCount} revisions found for {WorkItemCount} work items", revisions.Count, workItemIds.Count);

        return Result.Success(revisions);
    }

    /// <summary>
    /// The ids of the organization's work items, changed after <paramref name="changedSince"/>, that
    /// are in none of <paramref name="projectNames"/>.
    /// </summary>
    public async Task<Result<int[]>> GetIdsOfWorkItemsChangedOutsideProjects(string[] projectNames, DateTime changedSince, CancellationToken cancellationToken)
    {
        try
        {
            var ids = await _workItemClient.GetWorkItemIdsChangedOutsideProjects(projectNames, changedSince, cancellationToken).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{WorkItemIdCount} work items changed outside {ProjectCount} synced projects since {ChangedSince}", ids.Length, projectNames.Length, changedSince);

            return Result.Success(ids);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting work items changed outside the synced projects from Azure DevOps");
            return Result.Failure<int[]>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting work items changed outside the synced projects from Azure DevOps");
            return Result.Failure<int[]>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Looks up each of <paramref name="workItemIds"/> across the organization: which are now in none
    /// of <paramref name="projectNames"/>, and which Azure DevOps returned nothing for.
    /// </summary>
    public async Task<Result<AzureDevOpsWorkItemProjectCheck>> CheckWorkItemProjects(int[] workItemIds, string[] projectNames, CancellationToken cancellationToken)
    {
        try
        {
            if (workItemIds.Length == 0)
                return new AzureDevOpsWorkItemProjectCheck([], []);

            var projects = await _workItemClient.GetWorkItemProjects(workItemIds, cancellationToken).ConfigureAwait(false);

            // Azure DevOps project names are case-insensitive.
            var synced = new HashSet<string>(projectNames, StringComparer.OrdinalIgnoreCase);
            int[] outside = [.. projects.Where(p => !synced.Contains(p.Value)).Select(p => p.Key).Order()];
            int[] notReturned = [.. workItemIds.Distinct().Where(id => !projects.ContainsKey(id)).Order()];

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{OutsideCount} of {WorkItemCount} work items are outside the synced projects, and {NotReturnedCount} were not returned", outside.Length, workItemIds.Length, notReturned.Length);

            return new AzureDevOpsWorkItemProjectCheck(outside, notReturned);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting the projects of work items from Azure DevOps");
            return Result.Failure<AzureDevOpsWorkItemProjectCheck>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting the projects of work items from Azure DevOps");
            return Result.Failure<AzureDevOpsWorkItemProjectCheck>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// The project's recycle bin, plus, when <paramref name="typeChangedSince"/> is given, the items
    /// changed since then to a type outside <paramref name="syncedWorkItemTypes"/>.
    /// </summary>
    public async Task<Result<int[]>> GetDeletedWorkItemIds(string projectName, DateTime? typeChangedSince, string[] syncedWorkItemTypes, CancellationToken cancellationToken)
    {
        try
        {
            int[] recycleBinIds = await _workItemClient.GetDeletedWorkItemIds(projectName, cancellationToken).ConfigureAwait(false);

            // A work item that changed to a type outside the synced set looks "deleted" from the
            // workspace's perspective. Querying NOT IN over the synced types catches every other
            // type — including custom types in inherited processes — without maintaining a list of
            // non-synced type names. With no type filter every type is synced, so only the recycle
            // bin applies.
            int[] typeChangedIds = typeChangedSince.HasValue && syncedWorkItemTypes.Length > 0
                ? (await _workItemClient.GetWorkItemIds(projectName, typeChangedSince.Value, syncedWorkItemTypes, excludeWorkItemTypes: true, cancellationToken).ConfigureAwait(false)).Ids
                : [];

            int[] deletedWorkItemIds = [.. recycleBinIds.Concat(typeChangedIds).Distinct()];

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{WorkItemIdCount} deleted work item ids found for project {Project}", deletedWorkItemIds.Length, projectName);

            return Result.Success(deletedWorkItemIds);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (AzureDevOpsResponseException ex)
        {
            _logger.LogError(ex, "Exception thrown getting deleted work item ids for project {Project} from Azure DevOps", projectName);
            return Result.Failure<int[]>(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown getting deleted work item ids for project {Project} from Azure DevOps", projectName);
            return Result.Failure<int[]>(ErrorMessages.UnexpectedInRun);
        }
    }
}
