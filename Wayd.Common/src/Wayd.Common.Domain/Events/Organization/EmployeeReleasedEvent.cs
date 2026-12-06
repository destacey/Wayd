using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.Events.Organization;

/// <summary>
/// An admin released an employee from its people sync, so Wayd's admins write its details now and its access ends on
/// the date they set. It keeps its external reference, so the people sync of the same system can adopt it again.
/// </summary>
public sealed record EmployeeReleasedEvent : DomainEvent<EmployeeReleasedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public EmployeeReleasedEvent(Guid id, Connector connector, string? systemId, LocalDate accessEndDate, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Connector = connector;
        SystemId = systemId;
        AccessEndDate = accessEndDate;

        Timestamp = timestamp;
    }

    public Guid Id { get; }

    /// <summary>The kind of people system the employee was released from.</summary>
    public Connector Connector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? SystemId { get; }

    /// <summary>The last day the employee keeps access, now that the people sync no longer decides it.</summary>
    public LocalDate AccessEndDate { get; }

    [JsonIgnore]
    public string AggregateType => "Employee";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
