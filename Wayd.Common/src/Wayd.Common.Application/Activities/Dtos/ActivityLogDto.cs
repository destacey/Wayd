using Mapster;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Activities;

namespace Wayd.Common.Application.Activities.Dtos;

/// <summary>
/// One entry in the activity log: a business event recorded on a record, with who made the change, when, and the
/// event's serialized payload. Returned in pages by the Activity endpoints.
/// </summary>
public sealed record ActivityLogDto : IMapFrom<ActivityLogEntry>
{
    /// <summary>
    /// The entry's key, used only to tell one row from another. It is not the id of the event the entry records.
    /// </summary>
    /// <remarks>
    /// The event's own id is <see cref="ActivityLogEntry.EventId"/> and is not published: it identifies the event,
    /// not the entry, and nothing outside the log has a use for it.
    /// </remarks>
    public long Id { get; init; }

    /// <summary>
    /// Name of the domain event type that was raised, such as ProjectCreatedEvent; a superseding contract carries a
    /// version suffix such as V2.
    /// </summary>
    public required string EventType { get; init; }

    /// <summary>
    /// What kind of occurrence the event records: a creation, an update, a schedule or status change, and so on.
    /// </summary>
    public ActivityCategory Category { get; init; }

    /// <summary>
    /// Module the event was raised in, such as Ppm, Organization, Planning, ProductManagement or Work.
    /// </summary>
    public required string DomainArea { get; init; }

    /// <summary>Type of record the event was raised on, such as Project, Team or Product.</summary>
    public required string AggregateType { get; init; }

    /// <summary>Id of the record the event was raised on, of the type named by <c>aggregateType</c>.</summary>
    public Guid AggregateId { get; init; }

    /// <summary>
    /// The mechanism that made the change: a user, the system, an import, an integration sync, or an anonymous request.
    /// </summary>
    public EventActorKind ActorKind { get; init; }

    /// <summary>
    /// The employee behind the change. Null when no employee is linked to the account that made it, or the change was
    /// made by the system.
    /// </summary>
    public EmployeeNavigationDto? Employee { get; init; }

    /// <summary>
    /// The OAuth client the change was made through, such as an agent connected to the hosted MCP endpoint: its
    /// <c>client_id</c>, the URL of its metadata document, whose host identifies it. Null for a change made directly.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>When the event occurred, as a UTC instant.</summary>
    public Instant Timestamp { get; init; }

    /// <summary>
    /// Identifier shared by every entry caused by the same request or background operation; null when none was
    /// recorded.
    /// </summary>
    public string? CorrelationId { get; init; }

    /// <summary>Schema version of the event's payload, such as 1.0.</summary>
    public string EventVersion { get; init; } = "1.0";

    /// <summary>
    /// The event serialized as a JSON string, with camelCase enum values; its shape depends on <c>eventType</c> and
    /// <c>eventVersion</c>.
    /// </summary>
    public required string Payload { get; init; }

    /// <summary>
    /// Human-readable description of the event, derived from the event and record type names; null when none was
    /// recorded.
    /// </summary>
    public string? Summary { get; init; }

    /// <summary>
    /// Whether the entry was raised on another record and is listed here because its event names this one.
    /// <c>aggregateType</c> and <c>aggregateId</c> are then that other record.
    /// </summary>
    public bool IsRelated { get; init; }

    /// <summary>
    /// The record a related entry was raised on. Null when the entry is not related, or when the record could
    /// not be resolved, typically because it has since been removed.
    /// </summary>
    /// <remarks>
    /// Filled by the module reading the log, since the log holds ids only; <c>ActivityLogReader</c> names KPIs itself.
    /// </remarks>
    public NavigationDto? RaisedOn { get; init; }
}

