using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Integrations.AzureDevOps.Models.Contracts;
using Wayd.Integrations.AzureDevOps.Models.Projects;
using Wayd.Integrations.AzureDevOps.Utils;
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

    /// <summary>
    /// Each multi-line text field's format, keyed by field reference name: <c>markdown</c> for one an
    /// organization has switched to Markdown, otherwise <c>html</c>. Null when Azure DevOps leaves it out, and
    /// empty when the request names its <c>fields</c>: <c>workitemsbatch</c> reports no formats then, at 7.1 and
    /// 7.2-preview alike.
    /// </summary>
    [JsonPropertyName("multilineFieldsFormat")]
    public Dictionary<string, string>? MultilineFieldsFormat { get; set; }

    /// <summary>
    /// How a rich-text field holds its value. Once Azure DevOps reports formats at all, a field it leaves out is
    /// HTML, the format every field has until an organization switches it; a response with no formats, the property
    /// missing or empty, leaves the format unknown.
    /// </summary>
    internal RichTextFormat FormatOf(string fieldReferenceName)
    {
        if (MultilineFieldsFormat is null or { Count: 0 })
            return RichTextFormat.Unknown;

        foreach (var (field, format) in MultilineFieldsFormat)
        {
            if (string.Equals(field, fieldReferenceName, StringComparison.OrdinalIgnoreCase))
                return string.Equals(format, "markdown", StringComparison.OrdinalIgnoreCase)
                    ? RichTextFormat.Markdown
                    : RichTextFormat.Html;
        }

        return RichTextFormat.Html;
    }

    private bool _richTextConverted;

    /// <summary>
    /// Replaces the rich-text fields with their Markdown, once. The work item service calls it on each batch as it
    /// arrives, so a sync never holds the raw HTML, inline images and all, of more than one batch.
    /// </summary>
    /// <param name="keptAsPlainText">
    /// Told of each field that could not be converted and was kept as its plain text: its reference name and why.
    /// </param>
    internal void ConvertRichTextToMarkdown(Action<string, Exception>? keptAsPlainText = null)
    {
        if (_richTextConverted)
            return;

        Fields.Description = Convert(Fields.Description, WorkItemRichTextFields.Description);
        Fields.AcceptanceCriteria = Convert(Fields.AcceptanceCriteria, WorkItemRichTextFields.AcceptanceCriteria);
        Fields.ReproSteps = Convert(Fields.ReproSteps, WorkItemRichTextFields.ReproSteps);
        _richTextConverted = true;

        string? Convert(string? value, string field)
        {
            var markdown = RichTextMarkdown.ToMarkdown(value, FormatOf(field), out var cause);
            if (cause is not null)
                keptAsPlainText?.Invoke(field, cause);

            return markdown;
        }
    }
}

/// <summary>The reference names of the rich-text fields the item sync reads.</summary>
internal static class WorkItemRichTextFields
{
    public const string Description = "System.Description";
    public const string AcceptanceCriteria = "Microsoft.VSTS.Common.AcceptanceCriteria";
    public const string ReproSteps = "Microsoft.VSTS.TCM.ReproSteps";
}

internal static class WorkItemResponseExtensions
{
    private static readonly double _defaultStackRank = 999_999_999_999D;

    public static AzdoWorkItem ToAzdoWorkItem(this WorkItemResponse workItem, IterationDto? iteration)
    {
        var created = Instant.FromDateTimeOffset(workItem.Fields.CreatedDate);
        Instant? activated = workItem.Fields.ActivatedDate.HasValue ? Instant.FromDateTimeUtc(workItem.Fields.ActivatedDate.Value) : null;
        Instant? closed = workItem.Fields.ClosedDate.HasValue ? Instant.FromDateTimeUtc(workItem.Fields.ClosedDate.Value) : null;
        workItem.ConvertRichTextToMarkdown();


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
            Description = workItem.Fields.Description,
            AcceptanceCriteria = workItem.Fields.AcceptanceCriteria,
            ReproSteps = workItem.Fields.ReproSteps,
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
