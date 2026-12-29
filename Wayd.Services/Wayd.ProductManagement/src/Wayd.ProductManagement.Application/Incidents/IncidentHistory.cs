using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events.ProductManagement.Incidents;
using Wayd.Common.Domain.Links;

namespace Wayd.ProductManagement.Application.Incidents;

/// <summary>
/// Reads an incident's history the one way everything that shows it does: its Activity, its conversation and the
/// followed record.
/// </summary>
internal static class IncidentHistory
{
    /// <summary>The aggregate type an incident's events are filed under.</summary>
    public const string AggregateType = "Incident";

    /// <summary>
    /// One page of the incident's history, newest first. A change to one of its web links is recorded by the link
    /// and again on the incident's timeline, and is listed once, as the link's entry.
    /// </summary>
    public static Task<PagedResponse<ActivityLogDto>> Read(
        IActivityLogReader activityLogReader,
        Guid incidentId,
        PageRequest paging,
        CancellationToken cancellationToken) =>
        activityLogReader.ReadWithoutRepeats(
            incidentId,
            AggregateType,
            repeatingEventType: nameof(IncidentTimelineLinkRecordedEvent),
            heldType: nameof(Link),
            paging,
            cancellationToken);
}
