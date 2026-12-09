using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.AppIntegrations.Connections;

namespace Wayd.Web.Api.Controllers.AppIntegrations;

[Route("api/app-integrations/connections/azure-openai")]
[ApiController]
public class AzureOpenAIConnectionsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpPost("test")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Connections)]
    [EndpointSummary("Test Azure OpenAI connection configuration.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> TestConfig(TestAzureOpenAIConnectionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.BaseUrl) || string.IsNullOrWhiteSpace(request.ApiKey))
            return BadRequest(ProblemDetailsExtensions.ForBadRequest("BaseUrl and ApiKey required.", HttpContext));

        // TODO: test the connection through an Azure OpenAI service; until then only the fields are checked.
        return await Task.FromResult(NoContent());
    }
}
