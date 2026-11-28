using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Common.Domain.Replication;
using NodaTime;

namespace Wayd.Work.Domain.Models;

/// <summary>
/// The Work module's copy of an outside system, kept by the <c>ExternalSystem*</c> events (see
/// <see cref="ReplicaWatermark"/> for how it orders them). Work records find theirs by <see cref="Connector"/> and
/// <see cref="SystemId"/> from their external reference, and build their links to it from
/// <see cref="LinkTemplates"/>.
/// </summary>
public sealed class WorkExternalSystem : ISimpleExternalSystem
{
    private WorkExternalSystem() { }

    /// <param name="system">The system's state as read from its source.</param>
    /// <param name="asOf">
    /// The timestamp of the change that led to the copy being created. Every group is stamped with it, so an
    /// older event still in flight is skipped rather than rolling back state the source already moved past.
    /// </param>
    public WorkExternalSystem(ISimpleExternalSystem system, Instant asOf)
    {
        Id = system.Id;
        Connector = system.Connector;
        SystemId = system.SystemId;
        Name = system.Name;
        LinkTemplates = system.LinkTemplates;
        Watermarks = WorkExternalSystemWatermarks.At(asOf);
    }

    public Guid Id { get; private set; }

    /// <summary>The kind of system. Never changes.</summary>
    public Connector Connector { get; private set; }

    /// <summary>The system's own identifier for itself. Never changes.</summary>
    public string SystemId { get; private set; } = default!;

    public string Name { get; private set; } = default!;
    public ExternalLinkTemplates LinkTemplates { get; private set; } = ExternalLinkTemplates.None;
    public WorkExternalSystemWatermarks Watermarks { get; private set; } = WorkExternalSystemWatermarks.None;

    /// <summary>Applies a change to the name and link templates made at <paramref name="timestamp"/>.</summary>
    /// <returns>False when a newer change already applied, or when the copy already holds this one.</returns>
    public bool ApplyDetails(string name, ExternalLinkTemplates linkTemplates, Instant timestamp)
    {
        if (ReplicaWatermark.IsStale(Watermarks.Details, timestamp)
            || (Name == name && LinkTemplates == linkTemplates && Watermarks.Details == timestamp))
        {
            return false;
        }

        Name = name;
        LinkTemplates = linkTemplates;
        Watermarks = Watermarks with { Details = timestamp };
        return true;
    }

    /// <summary>
    /// Brings the copy in line with the source as read at <paramref name="asOf"/>.
    /// </summary>
    /// <remarks>
    /// Details that already match keep their watermark: stamping it would skip a change the read could not see, one
    /// timestamped before <paramref name="asOf"/> but committed after it. Details holding a change newer than the
    /// read are left alone too, because the read is the older of the two.
    /// </remarks>
    /// <returns>Whether anything changed.</returns>
    public bool Resync(ISimpleExternalSystem system, Instant asOf)
    {
        if (system.Id != Id)
            throw new InvalidOperationException("Cannot resync WorkExternalSystem with a different Id.");

        if ((Name == system.Name && LinkTemplates == system.LinkTemplates)
            || ReplicaWatermark.IsStale(Watermarks.Details, asOf))
        {
            return false;
        }

        Name = system.Name;
        LinkTemplates = system.LinkTemplates;
        Watermarks = Watermarks with { Details = asOf };
        return true;
    }
}
