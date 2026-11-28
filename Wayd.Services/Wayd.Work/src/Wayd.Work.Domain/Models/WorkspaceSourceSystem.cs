namespace Wayd.Work.Domain.Models;

/// <summary>
/// The outside system a workspace corresponds to, as Work's <see cref="WorkExternalSystem"/> copy describes it, found
/// by the connector and system id in the workspace's external reference. Read-only: it is a join worked out when a
/// query runs, never stored, so a renamed or moved system changes every link at once.
/// </summary>
/// <remarks>
/// Absent for a workspace with no external reference, or whose system Work holds no copy of yet. A released
/// workspace keeps its reference, so it keeps its links.
/// </remarks>
public sealed class WorkspaceSourceSystem
{
    private WorkspaceSourceSystem() { }

    /// <summary>The workspace this describes the system of.</summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>The system's name, which labels links to it.</summary>
    public string SystemName { get; private set; } = default!;

    /// <summary>Where the system shows a work item; see <see cref="ExternalLinkTemplates.WorkItem"/>.</summary>
    public string? WorkItemUrlTemplate { get; private set; }

    /// <summary>Where the system shows the workspace; see <see cref="ExternalLinkTemplates.Workspace"/>.</summary>
    public string? WorkspaceUrlTemplate { get; private set; }
}
