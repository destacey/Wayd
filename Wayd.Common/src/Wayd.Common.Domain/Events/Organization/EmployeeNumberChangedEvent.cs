using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Organization;

/// <summary>
/// An admin corrected an employee's number, as before switching to a people source that matches employees by
/// number. Raised on synced employees too: the number is the one field an admin may change on them.
/// </summary>
public sealed record EmployeeNumberChangedEvent : DomainEvent<EmployeeNumberChangedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public EmployeeNumberChangedEvent(Guid id, string previousEmployeeNumber, string employeeNumber, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        PreviousEmployeeNumber = previousEmployeeNumber;
        EmployeeNumber = employeeNumber;

        Timestamp = timestamp;
    }

    public Guid Id { get; }

    /// <summary>The number the employee had before the change.</summary>
    public string PreviousEmployeeNumber { get; }

    /// <summary>The number the employee has now.</summary>
    public string EmployeeNumber { get; }

    [JsonIgnore]
    public string AggregateType => "Employee";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
