using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.SystemSettings.General.Dtos;
using Wayd.Common.Application.SystemSettings.General.Queries;
using Wayd.Common.Application.SystemSettings.ProductTags.Dtos;
using Wayd.Common.Application.SystemSettings.ProductTags.Queries;
using Wayd.Common.Application.SystemSettings.Scheduling.Dtos;
using Wayd.Common.Application.SystemSettings.Scheduling.Queries;
using Wayd.Common.Application.SystemSettings.KpiMetrics.Dtos;
using Wayd.Common.Application.SystemSettings.KpiMetrics.Queries;
using Wayd.Common.Application.SystemSettings.SprintMetrics.Dtos;
using Wayd.Common.Application.SystemSettings.SprintMetrics.Queries;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Dtos;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Queries;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Admin.SystemSettings;

namespace Wayd.Web.Api.Controllers.Admin;

/// <summary>
/// The organization-wide system settings, one section per group of related settings, each with its change history.
/// </summary>
/// <remarks>
/// Reading a section needs <c>Permissions.SystemSettings.View</c> and changing one <c>Permissions.SystemSettings.Update</c>.
/// Only the actions marked <c>[McpTool]</c> are agent tools, and all of them belong to the Teams toolset and the
/// wayd-teams skill, because the attribute is the controller's. A tool for a section that is not about teams moves its
/// section to a controller of its own, with its own toolset.
/// </remarks>
[Route("api/admin/settings")]
[ApiController]
[McpTools(McpToolset.Teams, "wayd-teams")]
public class SystemSettingsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet("general")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the general settings, including the system time zone.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<GeneralSettingsDto>> GetGeneralSettings(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetGeneralSettingsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("general")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [EndpointSummary("Update the general settings, including the system time zone.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateGeneralSettings([FromBody] UpdateGeneralSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateGeneralSettingsCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("general/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the general settings' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetGeneralSettingsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetGeneralSettingsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }

    [HttpGet("scheduling")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the scheduling settings.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<SchedulingSettingsDto>> GetSchedulingSettings(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetSchedulingSettingsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("scheduling")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [EndpointSummary("Update the scheduling settings.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateSchedulingSettings([FromBody] UpdateSchedulingSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateSchedulingSettingsCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("scheduling/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the scheduling settings' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetSchedulingSettingsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetSchedulingSettingsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }

    [HttpGet("sprint-metrics")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the sprint metrics settings.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<SprintMetricsSettingsDto>> GetSprintMetricsSettings(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetSprintMetricsSettingsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("sprint-metrics")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [EndpointSummary("Update the sprint metrics settings.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateSprintMetricsSettings([FromBody] UpdateSprintMetricsSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateSprintMetricsSettingsCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("sprint-metrics/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the sprint metrics settings' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetSprintMetricsSettingsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetSprintMetricsSettingsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }

    [HttpGet("kpi-metrics")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the KPI metrics settings.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<KpiMetricsSettingsDto>> GetKpiMetricsSettings(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetKpiMetricsSettingsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("kpi-metrics")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [EndpointSummary("Update the KPI metrics settings.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateKpiMetricsSettings([FromBody] UpdateKpiMetricsSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateKpiMetricsSettingsCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("kpi-metrics/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the KPI metrics settings' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetKpiMetricsSettingsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetKpiMetricsSettingsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }

    [HttpGet("product-tags")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the product tag settings.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductTagSettingsDto>> GetProductTagSettings(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetProductTagSettingsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("product-tags")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [EndpointSummary("Update the product tag settings.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateProductTagSettings([FromBody] UpdateProductTagSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateProductTagSettingsCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("product-tags/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the product tag settings' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetProductTagSettingsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetProductTagSettingsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }

    private const string TeamMetricDefaultsDocs =
        "A methodology's default team metric set is what a team of that methodology shows until it saves a set of its own, and in what order. Until an admin chooses one it is the set Wayd ships; a change reaches every team that has not saved its own set, and a team that has keeps it. Only membership and order are chosen: every metric that applies to a methodology stays available to its teams. A metric that needs a reporting cadence, such as velocity on Kanban, is left out for a team without one.";

    [HttpGet("team-metric-defaults")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [McpTool("SystemSettings_GetTeamMetricDefaults", "Get the organization's default team metric sets")]
    [EndpointSummary("Get the organization's default team metric set for each methodology.")]
    [EndpointDescription(
        $"{TeamMetricDefaultsDocs} Returns, for each methodology, whether the organization has chosen its set (`isCustomized`) and every metric that applies to it: those in the set first with their `position`, then the rest by name with none. Needs `Permissions.SystemSettings.View`.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamMetricDefaultsDto>> GetTeamMetricDefaults(CancellationToken cancellationToken)
    {
        var settings = await _dispatcher.Send(new GetTeamMetricDefaultsQuery(), cancellationToken);
        return Ok(settings);
    }

    [HttpPut("team-metric-defaults/{methodology}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [McpTool("SystemSettings_SetTeamMetricDefaults", "Choose a methodology's default team metric set")]
    [EndpointSummary("Choose the metrics in a methodology's default team set, and their order.")]
    [EndpointDescription(
        $"{TeamMetricDefaultsDocs} Replaces the methodology's set with `metrics`, in order: at least one code, each once, each a metric that applies to the methodology, and at least one that teams without a reporting cadence can show. List the codes with SystemSettings_GetTeamMetricDefaults. Every other metric that applies is left out, and stays out; a metric Wayd adds later joins the set at its end only when Wayd ships it in that methodology's default set. Needs `Permissions.SystemSettings.Update`.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> SetTeamMetricDefaults(Methodology methodology, [FromBody] SetTeamMetricDefaultsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToSetTeamMetricDefaultsCommand(methodology), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpDelete("team-metric-defaults/{methodology}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.SystemSettings)]
    [McpTool("SystemSettings_ResetTeamMetricDefaults", "Return a methodology's default team metric set to Wayd's")]
    [EndpointSummary("Return a methodology's default team metric set to the one Wayd ships.")]
    [EndpointDescription(
        $"{TeamMetricDefaultsDocs} Drops the organization's choice for the methodology, so its teams without a set of their own show the set Wayd ships again. Succeeds, changing nothing, when there is no choice to drop. Needs `Permissions.SystemSettings.Update`.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ResetTeamMetricDefaults(Methodology methodology, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ResetTeamMetricDefaultsCommand(methodology), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("team-metric-defaults/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.SystemSettings)]
    [EndpointSummary("Get the default team metric sets' change history.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetTeamMetricDefaultsActivities([FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var activities = await _dispatcher.Send(new GetTeamMetricDefaultsActivitiesQuery(new PageRequest(page, pageSize)), cancellationToken);
        return Ok(activities);
    }
}
