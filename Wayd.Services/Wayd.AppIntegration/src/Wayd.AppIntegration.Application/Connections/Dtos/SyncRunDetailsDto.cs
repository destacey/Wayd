using Mapster;
using NodaTime;
using Wayd.Common.Application.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.AppIntegration.Application.Connections.Dtos;

/// <summary>One sync run of a connection, with its connector-specific details; returned by the get-sync-run operation.</summary>
public sealed record SyncRunDetailsDto : IMapFrom<SyncRun>
{
    /// <summary>The sync run's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The id of the connection the run synced. The run is kept after that connection is deleted.</summary>
    public Guid ConnectionId { get; set; }

    /// <summary>The connector of the connection the run synced.</summary>
    public Connector ConnectorType { get; set; }

    /// <summary>When the run started.</summary>
    public Instant StartedAt { get; set; }

    /// <summary>When the run succeeded, failed or was cancelled; null while it is running.</summary>
    public Instant? FinishedAt { get; set; }

    /// <summary>Where the run stands: Running until it succeeds, fails or is cancelled.</summary>
    public SyncRunStatus Status { get; set; }

    /// <summary>What started the run: the schedule, a user, or an API call.</summary>
    public SyncTriggerSource TriggerSource { get; set; }

    /// <summary>Whether the run synced all data (Full) or only what changed since the last sync (Differential).</summary>
    public SyncType SyncType { get; set; }

    /// <summary>How many workspaces a work sync set out to sync; 0 for a people sync.</summary>
    public int WorkspacesPlanned { get; set; }

    /// <summary>How many workspaces the run synced without error; 0 for a people sync.</summary>
    public int WorkspacesSucceeded { get; set; }

    /// <summary>How many workspaces the run failed to sync; 0 for a people sync.</summary>
    public int WorkspacesFailed { get; set; }

    /// <summary>How many work items the run synced across the workspaces that succeeded; 0 for a people sync.</summary>
    public int WorkItemsProcessed { get; set; }

    /// <summary>How many errors the run recorded, including a failed workspace and the failure that ended the run.</summary>
    public int ErrorsCount { get; set; }

    /// <summary>The error that failed the run; null unless <c>status</c> is Failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Connector-specific per-run details as a JSON string. The shape varies by connector
    /// category: work-sync runs carry an array of workspace details, people-sync runs carry a
    /// single employees summary object.
    /// </summary>
    /// <remarks>Parsed by the matching frontend detail view.</remarks>
    public string? DetailsJson { get; set; }
}
