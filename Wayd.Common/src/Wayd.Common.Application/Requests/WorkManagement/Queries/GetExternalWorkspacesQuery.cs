using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums;

namespace Wayd.Common.Application.Requests.WorkManagement.Queries;

/// <summary>
/// The Wayd workspaces that already correspond to some of an outside system's projects, found by the full external
/// reference. A workspace with no system id recorded also matches, since it predates the system id and a project's
/// id is unique across systems. A project with no workspace is missing from the result.
/// </summary>
/// <param name="ExternalIds">The projects' ids in the outside system.</param>
public sealed record GetExternalWorkspacesQuery(Connector Connector, string SystemId, IReadOnlyCollection<string> ExternalIds)
    : IQuery<IReadOnlyList<ExternalWorkspaceDto>>;

/// <summary>A Wayd workspace found by its external reference.</summary>
/// <param name="ExternalId">The project's id in the outside system.</param>
/// <param name="SystemId">The system id the workspace records, or null when it predates the system id.</param>
/// <param name="Ownership">Managed while a sync writes it; Owned once an admin has released it to Wayd.</param>
/// <param name="WorkProcessId">The Wayd work process the workspace follows.</param>
public sealed record ExternalWorkspaceDto(
    Guid Id,
    string Key,
    string Name,
    string ExternalId,
    string? SystemId,
    Ownership Ownership,
    Guid WorkProcessId,
    bool IsActive);
