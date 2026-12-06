using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Application.Requests.WorkManagement.Commands;

/// <summary>
/// Hands a workspace that was released to Wayd back to a sync, as the outside project it was released from. Its id,
/// key and work items are kept. Linking it to the adopting connection is the caller's next step.
/// </summary>
/// <param name="WorkspaceId">The Wayd workspace to adopt.</param>
/// <param name="Connector">The kind of outside system adopting it.</param>
/// <param name="SystemId">The instance of that system, such as an Azure DevOps organization's id.</param>
/// <param name="ExternalId">The project's id in that system.</param>
public sealed record AdoptExternalWorkspaceCommand(Guid WorkspaceId, Connector Connector, string SystemId, string ExternalId) : ICommand;
