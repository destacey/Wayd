using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Integrations.AzureDevOps.Models.Contracts;
using Wayd.Integrations.AzureDevOps.Models.Projects;
using NodaTime;

namespace Wayd.Integrations.AzureDevOps.Models.WorkItems;

internal class WorkItemResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("rev")]
    public int? Rev { get; set; }

    [JsonPropertyName("fields")]
    public required WorkItemFieldsResponse Fields { get; set; }
}

internal static class WorkItemResponseExtensions
{
    private static readonly double _defaultStackRank = 999_999_999_999D;

    public static AzdoWorkItem ToAzdoWorkItem(this WorkItemResponse workItem, IterationDto? iteration)
    {
        var created = Instant.FromDateTimeOffset(workItem.Fields.CreatedDate);
        Instant? activated = workItem.Fields.ActivatedDate.HasValue ? Instant.FromDateTimeUtc(workItem.Fields.ActivatedDate.Value) : null;
        Instant? closed = workItem.Fields.ClosedDate.HasValue ? Instant.FromDateTimeUtc(workItem.Fields.ClosedDate.Value) : null;


        return new AzdoWorkItem()
        {
            Id = workItem.Id,
            Title = workItem.Fields.Title,
            WorkType = workItem.Fields.WorkItemType,
            WorkStatus = workItem.Fields.State,
            ParentId = workItem.Fields.Parent,
            AssignedTo = workItem.Fields.AssignedTo?.ToUserRef(),
            Created = created,
            CreatedBy = workItem.Fields.CreatedBy?.ToUserRef(),
            LastModified = Instant.FromDateTimeOffset(workItem.Fields.ChangedDate),
            LastModifiedBy = workItem.Fields.ChangedBy?.ToUserRef(),
            Priority = workItem.Fields.Priority,
            StackRank = workItem.Fields.StackRank > 0 ? workItem.Fields.StackRank : _defaultStackRank,
            ActivatedTimestamp = activated.HasValue
                ? activated < created ? created : activated
                : null,
            DoneTimestamp = closed.HasValue
                ? closed < created ? created : closed
                : null,
            TeamId = iteration?.TeamId,
            ExternalTeamIdentifier = iteration?.Identifier.ToString(),
            IterationId = iteration is not null ? workItem.Fields.IterationId : null,
            StoryPoints = ClampEstimate(workItem.Fields.StoryPoints),
            Effort = ClampEstimate(workItem.Fields.Effort),
            Size = ClampEstimate(workItem.Fields.Size),
            Tags = string.IsNullOrWhiteSpace(workItem.Fields.Tags)
                ? []
                : [.. workItem.Fields.Tags.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)],
        };
    }

    /// <summary>An estimate with negative values clamped to 0, which Wayd rejects.</summary>
    internal static double? ClampEstimate(double? value) => value < 0 ? 0 : value;

    public static List<IExternalWorkItem> ToIExternalWorkItems(this List<WorkItemResponse> workItems, List<IterationDto> iterations, ILogger logger)
    {
        var iterationsDictionary = iterations.ToDictionary(x => x.Id, x => x);
        var result = new List<IExternalWorkItem>(workItems.Count);
        foreach (var workItem in workItems)
        {
            // IterationId 0 means no iteration assigned — routine for backlog items, so do not log it.
            // A non-zero id missing from the synced set (e.g. created after the iteration snapshot) is
            // worth a warning. Either way the item syncs with no iteration or team.
            if (!iterationsDictionary.TryGetValue(workItem.Fields.IterationId, out var iteration) && workItem.Fields.IterationId != 0)
            {
                logger.LogWarning("Work item {WorkItemId} references iteration {IterationId}, which was not found in the synced iteration set. Syncing without an iteration/team assignment.", workItem.Id, workItem.Fields.IterationId);
            }

            result.Add(workItem.ToAzdoWorkItem(iteration));
        }
        return result;
    }
}
