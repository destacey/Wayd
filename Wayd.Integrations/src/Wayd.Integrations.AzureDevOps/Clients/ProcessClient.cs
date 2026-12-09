using Wayd.Integrations.AzureDevOps.Models.Contracts;
using Wayd.Integrations.AzureDevOps.Models.Processes;
using RestSharp;

namespace Wayd.Integrations.AzureDevOps.Clients;

internal sealed class ProcessClient : BaseClient
{
    internal ProcessClient(HttpClient httpClient, string organizationUrl, string token, string apiVersion)
        : base(httpClient, organizationUrl, token, apiVersion)
    { }

    internal async Task<RestResponse<AzdoListResponse<ProcessDto>>> GetProcesses(CancellationToken cancellationToken)
    {
        var request = new RestRequest("/_apis/work/processes", Method.Get);
        SetupRequest(request);
        request.AddParameter("$expand", "projects");

        return await ExecuteAsync<AzdoListResponse<ProcessDto>>(request, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<RestResponse<ProcessDto>> GetProcess(Guid processId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/_apis/work/processes/{processId}", Method.Get);
        SetupRequest(request);
        request.AddParameter("$expand", "projects");

        return await ExecuteAsync<ProcessDto>(request, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<RestResponse<AzdoListResponse<ProcessWorkItemTypeDto>>> GetWorkItemTypes(Guid processId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/_apis/work/processes/{processId}/workitemtypes", Method.Get);
        SetupRequest(request);
        request.AddParameter("$expand", "states,behaviors");

        // A hidden inherited state is listed twice under one id; ToAzdoWorkType resolves the copies.

        return await ExecuteAsync<AzdoListResponse<ProcessWorkItemTypeDto>>(request, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<RestResponse<AzdoListResponse<ProcessWorkItemStateDto>>> GetWorkItemTypeStates(Guid processId, string workItemTypeReferenceName, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/_apis/work/processes/{processId}/workitemtypes/{workItemTypeReferenceName}/states", Method.Get);
        SetupRequest(request);

        return await ExecuteAsync<AzdoListResponse<ProcessWorkItemStateDto>>(request, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<RestResponse<AzdoListResponse<BehaviorDto>>> GetBehaviors(Guid processId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/_apis/work/processes/{processId}/behaviors", Method.Get);
        SetupRequest(request);

        return await ExecuteAsync<AzdoListResponse<BehaviorDto>>(request, cancellationToken).ConfigureAwait(false);
    }
}
