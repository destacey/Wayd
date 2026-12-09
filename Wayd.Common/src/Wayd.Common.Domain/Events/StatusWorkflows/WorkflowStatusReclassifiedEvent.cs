using System.Text.Json.Serialization;
using Wayd.Common.Domain.Events;
using NodaTime;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Common.Domain.Events.StatusWorkflows;

/// <summary>
/// A status moved to a different category.
/// </summary>
/// <remarks>
/// Looks like configuration and is not. Every record holding this status rolls up under the new
/// category from now on, so a count of what is Done or Removed changes without any record having
/// moved — the same reason <c>EnvironmentReclassifiedEventV2</c> is its own event rather than part of a
/// generic update.
/// <para>
/// Records carry a denormalized category, so they are stale until remapped; a consumer reading those
/// counts needs to know this happened.
/// </para>
/// <para>
/// Raised by <c>StatusWorkflow.ReclassifyStatus</c>, which is Draft-only for exactly the reason above:
/// on a published workflow the records carrying a denormalized category would all be left disagreeing
/// with the status they point at, and moving those is a remap rather than an edit. Also raised by
/// <c>StatusWorkflow.SyncFromSource</c> when a managed workflow's source moves a status to another category;
/// that workflow is published, so the owning module re-stamps the records holding the status.
/// </para>
/// </remarks>
public sealed record WorkflowStatusReclassifiedEvent : DomainEvent<WorkflowStatusReclassifiedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    public WorkflowStatusReclassifiedEvent(
        Guid workflowId,
        Guid statusId,
        string statusName,
        string ownerType,
        StatusCategory fromCategory,
        StatusCategory toCategory,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        WorkflowId = workflowId;
        StatusId = statusId;
        StatusName = statusName;
        OwnerType = ownerType;
        FromCategory = fromCategory;
        ToCategory = toCategory;

        Timestamp = timestamp;
    }

    public Guid WorkflowId { get; }
    public Guid StatusId { get; }
    public string StatusName { get; }
    public string OwnerType { get; }
    public StatusCategory FromCategory { get; }
    public StatusCategory ToCategory { get; }

    [JsonIgnore]
    public string AggregateType => "Workflow";
    [JsonIgnore]
    public Guid AggregateId => WorkflowId;
}
