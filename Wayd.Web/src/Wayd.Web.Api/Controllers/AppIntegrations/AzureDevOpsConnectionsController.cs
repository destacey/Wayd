using Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.AppIntegration.Application.Interfaces;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Organization.Application.BaseTeams.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.AppIntegrations.Connections;

namespace Wayd.Web.Api.Controllers.AppIntegrations;

[Route("api/app-integrations/connections/azure-devops")]
[ApiController]
public class AzureDevOpsConnectionsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpPost("{id}/sync-organization")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Sync Azure DevOps organization processes and projects.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> SyncOrganizationConfiguration(
        Guid id,
        [FromServices] IAzureDevOpsInitManager azureDevOpsInitManager,
        CancellationToken cancellationToken)
    {
        var result = await azureDevOpsInitManager.SyncOrganizationConfiguration(id, cancellationToken);
        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id}/init-workspace")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Set up an Azure DevOps project for syncing.")]
    [EndpointDescription("Creates the project's Wayd workspace. The project's work process is set up first when Wayd does not have it yet.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> InitWorkspaceIntegration(
        Guid id,
        InitWorkspaceIntegrationRequest request,
        [FromServices] IAzureDevOpsInitManager azureDevOpsInitManager,
        CancellationToken cancellationToken)
    {
        if (id != request.Id)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        var result = await azureDevOpsInitManager.InitWorkspaceIntegration(
            request.Id, request.ExternalId, request.WorkspaceKey, request.WorkspaceName, cancellationToken);

        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{id}/existing-workspaces")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Connections)]
    [EndpointSummary("Get the connection's projects that already have a Wayd workspace.")]
    [EndpointDescription("Lists the projects the connection has not set up whose Wayd workspace an earlier connection to the same organization created, each with the connection that holds it now. A managed one is taken over rather than set up again.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<AzureDevOpsExistingWorkspaceDto>>> GetExistingWorkspaces(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new GetAzureDevOpsExistingWorkspacesQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id}/workspaces/{workspaceExternalId}/take-over")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Take over an Azure DevOps project's Wayd workspace from an earlier connection.")]
    [EndpointDescription("Links the connection to the Wayd workspace an earlier connection to the same organization synced for the project, and removes it from that connection, in one step. The workspace keeps its id, key and work items, and the next sync carries on from where the earlier connection stopped. The project's work process is set up first when the connection does not have it yet.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> TakeOverWorkspace(
        Guid id,
        Guid workspaceExternalId,
        [FromServices] IAzureDevOpsInitManager azureDevOpsInitManager,
        CancellationToken cancellationToken)
    {
        var result = await azureDevOpsInitManager.TakeOverWorkspaceIntegration(id, workspaceExternalId, cancellationToken);
        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id}/workspaces/{workspaceExternalId}/adopt")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Adopt an Azure DevOps project's Wayd workspace that was released to Wayd.")]
    [EndpointDescription("Hands the released workspace back to a sync as the project it was released from, and links the connection to it. The workspace keeps its id, key and work items, and the connection's next sync adopts the project's released iterations too. The project's work process is set up first when the connection does not have it yet.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> AdoptWorkspace(
        Guid id,
        Guid workspaceExternalId,
        [FromServices] IAzureDevOpsInitManager azureDevOpsInitManager,
        CancellationToken cancellationToken)
    {
        var result = await azureDevOpsInitManager.AdoptWorkspaceIntegration(id, workspaceExternalId, cancellationToken);
        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id}/workspaces/{workspaceExternalId}/sync")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Turn syncing on or off for an Azure DevOps project.")]
    [EndpointDescription("The project must already be set up. Its Wayd workspace and work items are kept either way.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> SetWorkspaceSync(
        Guid id,
        Guid workspaceExternalId,
        SetAzureDevOpsWorkspaceSyncRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetAzureDevOpsWorkspaceSyncCommand(id, workspaceExternalId, request.IsEnabled), cancellationToken);
        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{id}/teams")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Connections)]
    [EndpointSummary("Get Azure DevOps connection teams.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<AzureDevOpsWorkspaceTeamDto>>> GetConnectionTeams(
        Guid id, Guid? workspaceId, CancellationToken cancellationToken)
    {
        var teams = await _dispatcher.Send(new GetAzureDevOpsConnectionTeamsQuery(id, workspaceId), cancellationToken);
        return Ok(teams);
    }

    [HttpPost("{id}/teams")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Update Azure DevOps team mappings.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> MapConnectionTeams(
        Guid id,
        [FromBody] AzdoConnectionTeamMappingsRequest request,
        CancellationToken cancellationToken)
    {
        if (id != request.ConnectionId)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(nameof(id), nameof(request.ConnectionId), HttpContext));

        var teamIds = await _dispatcher.Send(new GetValidBaseTeamIdsQuery(), cancellationToken);
        var result = await _dispatcher.Send(request.ToUpdateAzureDevOpsConnectionTeamMappingsCommand(teamIds), cancellationToken);

        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("test")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Test Azure DevOps connection configuration.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> TestConfig(
        TestAzureDevOpsConnectionRequest request,
        [FromServices] IAzureDevOpsService azureDevOpsService)
    {
        if (string.IsNullOrWhiteSpace(request.Organization) || string.IsNullOrWhiteSpace(request.PersonalAccessToken))
            return BadRequest(ProblemDetailsExtensions.ForBadRequest("Organization and PAT required.", HttpContext));

        var config = new AzureDevOpsBoardsConnectionConfiguration(request.Organization, request.PersonalAccessToken);
        var result = await azureDevOpsService.TestConnection(new AzureDevOpsConnectionContext(config.Organization, config.PersonalAccessToken));

        return result.IsSuccess ? NoContent() : BadRequest(result.ToBadRequestObject(HttpContext));
    }
}
