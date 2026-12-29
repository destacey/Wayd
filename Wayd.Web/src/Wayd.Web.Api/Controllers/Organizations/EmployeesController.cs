using Microsoft.AspNetCore.Authorization;
using Microsoft.FeatureManagement.Mvc;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Organization.Application.EmployeeCapacities.Commands;
using Wayd.Organization.Application.EmployeeCapacities.Dtos;
using Wayd.Organization.Application.EmployeeCapacities.Queries;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Employees.Commands;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Employees.Queries;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Organization.Application.Teams.Dtos;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Organizations.Employees;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Web.Api.Controllers.Organizations;

[Route("api/organization/employees")]
[ApiController]
[McpTools(McpToolset.Organization, "wayd-employees")]
public class EmployeesController(
    ILogger<EmployeesController> logger,
    IDispatcher dispatcher,
    ICsvService csvService) : ControllerBase
{
    private readonly ILogger<EmployeesController> _logger = logger;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ICsvService _csvService = csvService;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get a list of all employees.")]
    [EndpointDescription(
        "Returns active employees only unless `includeInactive` is true, sorted by last name. An employee is the person record that role, assignee and `employeeId` fields take, not a sign-in account. Each carries its UUID `id` (what those fields and the other employee tools take), integer `key`, employee number, email, job title, department, `manager`, and `ownership`: `Managed` for one a people sync writes, `Owned` for one Wayd's admins do. Call it once and filter the result to resolve names to ids.")]
    [McpTool("Employees_GetList", "List employees")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<EmployeeListDto>>> GetList(CancellationToken cancellationToken, bool includeInactive = false)
    {
        var employees = await _dispatcher.Send(new GetEmployeesQuery(includeInactive), cancellationToken);
        return Ok(employees.OrderBy(e => e.LastName));
    }

    [HttpGet("{idOrKey}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get employee details using the Id or key.")]
    [EndpointDescription(
        "Takes the employee's UUID `id` or integer `key`; the other employee tools take the UUID only. Returns the name parts, every email address the person is known by, employee number, hire date, job details, `manager` and `isActive`, active or not. `ownership` says who writes the record: `Managed` when a people sync does (`connector` names its system, and the record is read-only in Wayd), `Owned` when Wayd's admins do (`accessEndDate` is the last day it keeps access).")]
    [McpTool("Employees_GetEmployee", "Get employee")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetailsDto>> GetEmployee(string idOrKey, CancellationToken cancellationToken)
    {
        var employee = await _dispatcher.Send(new GetEmployeeQuery(idOrKey), cancellationToken);

        return employee is not null
            ? Ok(employee)
            : NotFound();
    }

    [HttpGet("{idOrKey}/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary(
        "Get an employee's activity history, newest first: the record's creation, detail and work address changes, manager changes, employee number changes, activation and deactivation, a Wayd-owned record being taken over by a people sync or a synced one adopted by Wayd, and changes to allocations, time away, holiday calendar and working day hours.")]
    [EndpointDescription(
        "Takes the employee's UUID `id` or integer `key`. Each entry has a `category` (Created, Updated, ScheduleChanged, StatusChanged, StateChanged, Health, Removed, Baseline), an `actorKind` (User, System, Import, Sync, Anonymous) with the acting `employee` when there is one, a `timestamp`, a one-line `summary`, and a `payload`: the event's fields as a JSON string. A change carries both ends, the value before and after. People in a payload are employee ids, not user ids. Time away entries carry the dates and percentage, never the reason. A Baseline entry marks where tracking began for a record that already existed, holding what it looked like then; nothing before it was recorded. Paged: the response carries `totalCount` and `hasNextPage`. Returns 404 when no employee has the id or key.")]
    [McpTool("Employees_GetActivities", "Get employee activity history")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetActivities(string idOrKey, [FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var result = await _dispatcher.Send(new GetEmployeeActivitiesQuery(new IdOrKey(idOrKey), new PageRequest(page, pageSize)), cancellationToken);

        return result.Value is not null
            ? Ok(result.Value)
            : NotFound();
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Create, ApplicationResource.Employees)]
    [EndpointSummary("Create an employee.")]
    [EndpointDescription(
        "Adds an active person record by hand, for someone no people connector syncs, such as an outside advisor. The employee is owned by Wayd (`ownership` `Owned`): a people sync never updates or deactivates it, unless the sync later sends the same person on its configured match key and adopts it. Creates no sign-in account. `employeeNumber` must be unique across employees, at most 64 characters. `accessEndDate` is required and cannot be in the past; once that day has passed the employee, and any user linked to it, is deactivated. `employeeType` is free text. `managerId` is another employee's UUID; one that matches no employee is refused. Returns the new employee's id and key.")]
    [McpTool("Employees_Create", "Create employee", Destructive = false)]
    [ApiConventionMethod(typeof(WaydApiConventions), nameof(WaydApiConventions.CreateReturn201IdAndKey))]
    public async Task<ActionResult<ObjectIdAndKey>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCreateEmployeeCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetEmployee), new { idOrKey = result.Value.Id.ToString() }, result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("import")]
    [MustHavePermission(ApplicationAction.Import, ApplicationResource.Employees)]
    [EndpointSummary("Import employees from a csv file. Returns the run — 200 once it has finished, 202 while it is still queued or running.")]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [CsvImport(EmployeeImportDefinition.ImportKey)]
    public async Task<ActionResult> Import([FromForm, CsvRows(typeof(ImportEmployeeRequest))] IFormFile file, [FromQuery] Guid? submissionGroupId, [FromQuery] bool validateOnly, [FromServices] ImportSubmissionResponder responder, CancellationToken cancellationToken)
    {
        try
        {
            var importedEmployees = _csvService.ReadCsv<ImportEmployeeRequest>(file.OpenReadStream());

            List<SubmittedImportRow<ImportEmployeeDto>> rows = [];
            var validator = new ImportEmployeeRequestValidator();
            foreach (var employee in importedEmployees)
            {
                var validationResults = await validator.ValidateAsync(employee, cancellationToken);
                if (!validationResults.IsValid)
                {
                    foreach (var error in validationResults.Errors)
                    {
                        error.ErrorMessage = $"{error.ErrorMessage} (Employee Number: {employee.EmployeeNumber})";
                        ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
                    }
                    return UnprocessableEntity(ProblemDetailsExtensions.ForValidationErrors(ModelState, HttpContext));
                }

                rows.Add(new SubmittedImportRow<ImportEmployeeDto>(
                    employee.ImportId, employee.ToImportEmployeeDto()));
            }

            var result = await _dispatcher.Send(new ImportEmployeesCommand(rows, submissionGroupId, validateOnly), cancellationToken);

            return result.IsSuccess
                ? await responder.Respond(this, result.Value, cancellationToken)
                : BadRequest(result.ToBadRequestObject(HttpContext));
        }
        catch (CsvFileException ex)
        {
            return BadRequest(ProblemDetailsExtensions.ForBadRequest(ex.Message, HttpContext));
        }
    }

    [HttpPost("import-numbers")]
    [MustHavePermission(ApplicationAction.Import, ApplicationResource.Employees)]
    [EndpointSummary("Change employee numbers from a csv file. Returns the run — 200 once it has finished, 202 while it is still queued or running.")]
    [EndpointDescription(
        "Each row finds one employee already in Wayd by `CurrentEmployeeNumber`, `Email` (any work address), or both, and gives its `NewEmployeeNumber`. Employees not in the file are untouched, and synced employees are changed too: the number is the one field an admin may change on them. The file applies whole or not at all: a row fails when it finds no employee, when its number and email name different employees, when another row changes the same employee or gives the same new number, when another employee already has the new number (even one the file renumbers), or when the number was blocked by removing an invalid employee. A row whose employee already has the new number passes and changes nothing, so a file can be submitted again.")]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [CsvImport(EmployeeNumberImportDefinition.ImportKey)]
    public async Task<ActionResult> ImportNumbers([FromForm, CsvRows(typeof(ImportEmployeeNumberRequest))] IFormFile file, [FromQuery] Guid? submissionGroupId, [FromQuery] bool validateOnly, [FromServices] ImportSubmissionResponder responder, CancellationToken cancellationToken)
    {
        try
        {
            var importedRows = _csvService.ReadCsv<ImportEmployeeNumberRequest>(file.OpenReadStream());

            List<SubmittedImportRow<ImportEmployeeNumberChangeDto>> rows = [];
            var validator = new ImportEmployeeNumberRequestValidator();
            var rowNumber = 0;
            foreach (var row in importedRows)
            {
                rowNumber++;
                var validationResults = await validator.ValidateAsync(row, cancellationToken);
                if (!validationResults.IsValid)
                {
                    // Named by position: the row's numbers and email are personal data.
                    foreach (var error in validationResults.Errors)
                        ModelState.AddModelError(error.PropertyName, $"{error.ErrorMessage} (Row: {rowNumber})");

                    return UnprocessableEntity(ProblemDetailsExtensions.ForValidationErrors(ModelState, HttpContext));
                }

                rows.Add(new SubmittedImportRow<ImportEmployeeNumberChangeDto>(
                    row.ImportId, row.ToImportEmployeeNumberChangeDto()));
            }

            var result = await _dispatcher.Send(new ImportEmployeeNumbersCommand(rows, submissionGroupId, validateOnly), cancellationToken);

            return result.IsSuccess
                ? await responder.Respond(this, result.Value, cancellationToken)
                : BadRequest(result.ToBadRequestObject(HttpContext));
        }
        catch (CsvFileException ex)
        {
            return BadRequest(ProblemDetailsExtensions.ForBadRequest(ex.Message, HttpContext));
        }
    }

    [HttpPut("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Update an employee.")]
    [EndpointDescription(
        "This is a whole-record overwrite: every field is set from the request body, so an omitted field is cleared — including `managerId`, which removes the manager. Read the employee first and send back every value that should stay. The `id` in the body must match the path. `employeeNumber` must stay unique, and a `managerId` that matches no employee is refused. `accessEndDate` is required; a date already past deactivates the employee at the next access check, which runs hourly. Does not otherwise change whether the employee is active, with one exception: moving an access end date that had passed to today or later reactivates an inactive employee, and its linked user within the hour. Only an employee Wayd owns can be updated: one whose `ownership` is `Managed` is written by its people sync and is refused here; change it in its people system.")]
    [McpTool("Employees_Update", "Update employee")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Update(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        if (id != request.Id)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        var result = await _dispatcher.Send(request.ToUpdateEmployeeCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id:guid}/release")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Release an employee from its people sync.")]
    [EndpointDescription(
        "Hands an employee whose `ownership` is `Managed` to Wayd's admins: its people sync stops writing it and it can be updated like any employee Wayd owns. `accessEndDate` is required and must be today or later; once it has passed the employee is deactivated. Whether the employee is active does not change; use Employees_Activate to give an inactive one access back. The employee keeps its link to the people system's record, so if the sync still sends it on the connection's configured key, the sync adopts it again. Refused for an employee Wayd already owns.")]
    [McpTool("Employees_Release", "Release employee from sync")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Release(Guid id, ReleaseEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToReleaseEmployeeCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id:guid}/activate")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Activate an employee Wayd owns.")]
    [EndpointDescription(
        "Gives an inactive employee whose `ownership` is `Owned` its access back; its linked user follows within the hour. Pass `accessEndDate` (today or later) to move the employee's last day of access at the same time, which is required when its current one is missing or has passed, as it is for most inactive owned employees. Refused for an employee whose `ownership` is `Managed`, whose people system decides whether it is active. An employee that is already active, given no date, is left as it is.")]
    [McpTool("Employees_Activate", "Activate employee", Idempotent = true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Activate(Guid id, ActivateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToActivateEmployeeCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpDelete("{id:guid}")]
    [MustHavePermission(ApplicationAction.Delete, ApplicationResource.Employees)]
    [EndpointSummary("Delete an employee.")]
    [EndpointDescription(
        "Permanently deletes the employee record by UUID; returns 404 when no employee has the id. A people connector recreates an employee it still syncs at its next sync; to remove a synced record that should not exist, use Employees_RemoveInvalid instead.")]
    [McpTool("Employees_Delete", "Delete employee")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!await _dispatcher.Send(new EmployeeExistsQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(new DeleteEmployeeCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{id}/direct-reports")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get a list of direct reports for an employee.")]
    [EndpointDescription(
        "Takes the manager's UUID `id` and returns the active employees whose manager they are, sorted by last name: one level only, not the whole reporting tree. An unknown id returns an empty list.")]
    [McpTool("Employees_GetDirectReports", "List direct reports")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<EmployeeListDto>>> GetDirectReports(Guid id, CancellationToken cancellationToken)
    {
        var directReports = await _dispatcher.Send(new GetDirectReportsQuery(id), cancellationToken);
        return Ok(directReports.OrderBy(e => e.LastName));
    }


    [HttpPost("{id}/remove-invalid")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Remove invalid employee record from employee list.")]
    [EndpointDescription(
        "For a record a people connector synced that is not a real employee, such as a shared mailbox or service account. Clears the manager of its direct reports, deletes the employee, and blocks its employee number so the connector never brings it back; no tool undoes the block.")]
    [McpTool("Employees_RemoveInvalid", "Remove invalid employee")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> RemoveInvalid(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new RemoveInvalidEmployeeCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{id}/team-memberships")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get team memberships for an employee.")]
    [EndpointDescription(
        "Takes the employee's UUID `id` and returns one entry per team or team of teams they belong to, sorted by team name, each with the team and the member roles they hold on it. Membership is not allocation: Employees_GetAllocations says how much of their time each team has. Returns 404 when no employee has the id.")]
    [McpTool("Employees_GetTeamMemberships", "List employee team memberships")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<TeamMemberDto>>> GetTeamMemberships(Guid id, CancellationToken cancellationToken)
    {
        var memberships = await _dispatcher.Send(new GetEmployeeTeamMembershipsQuery(id), cancellationToken);

        return memberships is not null
            ? Ok(memberships)
            : NotFound();
    }

    [HttpGet("{id:guid}/allocations")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get how an employee's time is allocated to teams over time.")]
    [EndpointDescription(
        "Returns every allocation across all teams in date order: the team, the role the time is spent in when one was chosen, the date range (`end` is null when it has no end) and the `percent` of the employee's time. An employee's allocations never add up to more than 100% on any day. `canManage` says whether the caller may change that team's allocations. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_GetAllocations", "Get employee allocations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<EmployeeAllocationDto>>> GetAllocations(Guid id, CancellationToken cancellationToken)
    {
        var allocations = await _dispatcher.Send(new GetEmployeeAllocationsQuery(id), cancellationToken);

        return allocations is not null
            ? Ok(allocations)
            : NotFound();
    }

    [HttpPut("{id:guid}/allocations")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Teams)]
    [EndpointSummary("Set the share of an employee's time one or more teams have over date ranges.")]
    [EndpointDescription(
        "Each change replaces what its team and role have over its date range and leaves other days as they were, so a change inside a longer allocation splits it; a `percent` of 0 ends the allocation for the range. The changes apply together or not at all, and fail if any day would then exceed 100% across all teams. The caller must be a member of every team named, or of its team of teams, unless they hold the Administer Teams permission. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_ChangeAllocations", "Change employee allocations")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ChangeAllocations(Guid id, [FromBody] ChangeEmployeeAllocationsRequest request, CancellationToken cancellationToken)
    {
        if (!await _dispatcher.Send(new EmployeeExistsQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(request.ToChangeEmployeeAllocationsCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPost("{id:guid}/allocations/move")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Teams)]
    [EndpointSummary("Move a share of an employee's time from one team and role to another over a date range.")]
    [EndpointDescription(
        "Lowers the source and raises the target by `percent` on every day of the range as one change, so a fully allocated employee can be moved between teams. Fails if the source has less than `percent` on any day of the range. The caller must be a member of both teams, or of their teams of teams, unless they hold the Administer Teams permission. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_MoveAllocation", "Move employee allocation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MoveAllocation(Guid id, [FromBody] MoveEmployeeAllocationRequest request, CancellationToken cancellationToken)
    {
        if (!await _dispatcher.Send(new EmployeeExistsQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(request.ToMoveEmployeeAllocationCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("time-away-reasons")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get the reasons time away can be recorded for.")]
    [EndpointDescription(
        "Each reason's `code` is what a stretch of time away carries and what the time away requests accept. Requires the team-capacity-management feature flag; returns 404 when it is off.")]
    [McpTool("Employees_GetTimeAwayReasons", "List time away reasons")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TimeAwayReasonDto>>> GetTimeAwayReasons(CancellationToken cancellationToken)
    {
        var reasons = await _dispatcher.Send(new GetTimeAwayReasonsQuery(), cancellationToken);
        return Ok(reasons.OrderBy(r => r.Order));
    }

    [HttpGet("{id:guid}/time-away")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Employees)]
    [EndpointSummary("Get when an employee is away and the holiday calendar they take.")]
    [EndpointDescription(
        "Returns each stretch of time away in date order with the share of each day it takes (`percentAway`), and the holiday calendar the employee follows when it is not the system default. Time away lowers the employee's availability to every team they are allocated to and never counts toward their 100% allocation. `canManage` says whether the caller may record this employee's time away: the employee, anyone they report up to, and holders of the Manage Employee Time Away permission. Each stretch's `reason` is null unless `canManage` is true. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_GetTimeAway", "Get employee time away")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeTimeAwayDto>> GetTimeAway(Guid id, CancellationToken cancellationToken)
    {
        var timeAway = await _dispatcher.Send(new GetEmployeeTimeAwayQuery(id), cancellationToken);

        return timeAway is not null
            ? Ok(timeAway)
            : NotFound();
    }

    [HttpPost("{id:guid}/time-away")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [Authorize]
    [EndpointSummary("Record an employee as away for a stretch of days.")]
    [EndpointDescription(
        "Records the employee as away from every team they are allocated to for `percentAway` of each day from `start` to `end`. Stretches may overlap, but a day cannot add up to more than a whole day away. Needs no permission: allowed for the employee, anyone they report up to, and holders of the Manage Employee Time Away permission, and the caller must be linked to an employee. Returns the id of the time away. Requires the team-capacity-management feature flag; returns 404 when it is off. No employee having the id returns 404 to a caller allowed to manage any employee's time away and the same refusal as any other employee to everyone else.")]
    [McpTool("Employees_RecordTimeAway", "Record employee time away", Destructive = false)]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> RecordTimeAway(Guid id, [FromBody] EmployeeTimeAwayRequest request, CancellationToken cancellationToken)
    {
        if (await _dispatcher.Send(new IsTimeAwayEmployeeMissingQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(request.ToRecordEmployeeTimeAwayCommand(id), cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id:guid}/time-away/{timeAwayId:guid}")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [Authorize]
    [EndpointSummary("Change a stretch of an employee's time away.")]
    [EndpointDescription(
        "Changes its days, the share of each day it takes, or its reason. This is a whole-record overwrite: `start`, `end`, `percentAway` and `reason` are all set from the body, so read the stretch with Employees_GetTimeAway first and send back the values that should stay. Takes the employee's UUID and the stretch's `id`. Allowed for the same people as recording it. Requires the team-capacity-management feature flag; returns 404 when it is off. No employee having the id returns 404 to a caller allowed to manage any employee's time away and the same refusal as any other employee to everyone else.")]
    [McpTool("Employees_ChangeTimeAway", "Change employee time away")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ChangeTimeAway(Guid id, Guid timeAwayId, [FromBody] EmployeeTimeAwayRequest request, CancellationToken cancellationToken)
    {
        if (await _dispatcher.Send(new IsTimeAwayEmployeeMissingQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(request.ToChangeEmployeeTimeAwayCommand(id, timeAwayId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpDelete("{id:guid}/time-away/{timeAwayId:guid}")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [Authorize]
    [EndpointSummary("Remove a stretch of an employee's time away.")]
    [EndpointDescription(
        "The employee counts as available on those days again. Allowed for the same people as recording it, whether or not the employee is still active. Requires the team-capacity-management feature flag; returns 404 when it is off. No employee having the id returns 404 to a caller allowed to manage any employee's time away and the same refusal as any other employee to everyone else.")]
    [McpTool("Employees_RemoveTimeAway", "Remove employee time away")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemoveTimeAway(Guid id, Guid timeAwayId, CancellationToken cancellationToken)
    {
        if (await _dispatcher.Send(new IsTimeAwayEmployeeMissingQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(new RemoveEmployeeTimeAwayCommand(id, timeAwayId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id:guid}/holiday-calendar")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Set the holiday calendar an employee follows.")]
    [EndpointDescription(
        "Calendars are shared: assign the one for where the employee works, such as their country's. They take its holidays instead of the system default's, on every team they are allocated to; with none (`holidayCalendarId` null) they follow the system default. A team's own calendar never decides a person's holidays. Employees_GetTimeAway shows the calendar the employee follows now. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_ChangeHolidayCalendar", "Set employee holiday calendar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ChangeHolidayCalendar(Guid id, [FromBody] ChangeEmployeeHolidayCalendarRequest request, CancellationToken cancellationToken)
    {
        if (!await _dispatcher.Send(new EmployeeExistsQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(new ChangeEmployeeHolidayCalendarCommand(id, request.HolidayCalendarId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id:guid}/working-day-hours")]
    [FeatureGate(FeatureFlags.Names.TeamCapacityManagement)]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Employees)]
    [EndpointSummary("Set how many hours an employee's working day has.")]
    [EndpointDescription(
        "For someone whose working day is shorter or longer than the system's, such as a part-timer contracted for 4 hours a day; with none (`workingDayHours` null) they have the system's. The same on every team. Their allocation is a share of this day, so a part-timer allocated in full adds 4 hours, half a person-day of an 8-hour system day, to a team's capacity; time away entered in hours is a share of it. Employees_GetTimeAway shows the employee's own and the system's working day. Requires the team-capacity-management feature flag; returns 404 when it is off or no employee has the id.")]
    [McpTool("Employees_ChangeWorkingDayHours", "Set employee working day hours")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ChangeWorkingDayHours(Guid id, [FromBody] ChangeEmployeeWorkingDayHoursRequest request, CancellationToken cancellationToken)
    {
        if (!await _dispatcher.Send(new EmployeeExistsQuery(id), cancellationToken))
            return NotFound();

        var result = await _dispatcher.Send(new ChangeEmployeeWorkingDayHoursCommand(id, request.WorkingDayHours), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{id}/work-items")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.WorkItems)]
    [EndpointSummary("Get the work items assigned to an employee.")]
    [EndpointDescription(
        "Takes the employee's UUID `id` and returns the backlog-level (Requirement tier) work items assigned to them across every workspace; epics, features and tasks are left out. `statusCategories` narrows them to any of the codes `Proposed`, `Active`, `Done` and `Removed`. `doneFrom` and `doneTo` keep only work items finished in that window, so either one leaves out work not yet done; a time without a zone is read as UTC. When only the open count or the recent average cycle time is needed, use Employees_GetWorkItemsSummary. Needs the Work Items view permission.")]
    [McpTool("Employees_GetWorkItems", "List employee work items")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<WorkItemListDto>>> GetEmployeeWorkItems(
        Guid id,
        [FromQuery] StatusCategory[]? statusCategories,
        [FromQuery] DateTime? doneFrom,
        [FromQuery] DateTime? doneTo,
        CancellationToken cancellationToken)
    {
        return Ok(await _dispatcher.Send(new GetEmployeeWorkItemsQuery(id, statusCategories, UtcQueryTime.ToInstant(doneFrom), UtcQueryTime.ToInstant(doneTo)), cancellationToken));
    }

    [HttpGet("{id}/work-items/summary")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.WorkItems)]
    [EndpointSummary("Get an employee's open work item count and recent cycle time.")]
    [EndpointDescription(
        "Takes the employee's UUID `id`. Returns figures for the Requirement-tier work items assigned to them, without the items: `openWorkItemsCount`, those in a Proposed or Active status category, and `cycleTime`, over those done in the 90 days before today, through today, in the system time zone — the range the employee's cycle time report uses when given no dates. Items never activated, or done no later than they were activated, have no cycle time and are not counted in it. An unknown employee gets a count of zero and no average. Employees_GetWorkItems lists the items, and Employees_GetCycleTimeWorkItems those behind the cycle time. Needs the Work Items view permission.")]
    [McpTool("Employees_GetWorkItemsSummary", "Get employee work item summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmployeeWorkSummaryDto>> GetEmployeeWorkSummary(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _dispatcher.Send(new GetEmployeeWorkSummaryQuery(id), cancellationToken));
    }

    [HttpGet("{id}/cycle-time")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.WorkItems)]
    [EndpointSummary("Get the work items an employee completed over a date range, for their cycle time report.")]
    [EndpointDescription(
        "Takes the employee's UUID `id`. Returns the Requirement-tier work items assigned to them that were done between `from` and `to` (yyyy-MM-dd, inclusive; whole days in the system time zone, returned as `timeZone`), ordered by stack rank. Give both dates or neither: with neither, the range is the 90 days before today in that zone through today, and the response's `from` and `to` say which days it used. `to` must not be before `from` or after today in that zone. Each item's `cycleTime` is days from activated to done; an item never activated, or activated and done at the same moment, has none, and the Cycle Time report leaves it out. Needs the Work Items view permission.")]
    [McpTool("Employees_GetCycleTimeWorkItems", "Get employee cycle time work items")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CycleTimeWorkItemsDto>> GetEmployeeCycleTimeWorkItems(
        Guid id,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        if (!IsoDateQuery.TryParse(from, out var firstDay) || !IsoDateQuery.TryParse(to, out var lastDay))
            return BadRequest(ProblemDetailsExtensions.ForBadRequest(IsoDateQuery.FormatError, HttpContext));

        var result = await _dispatcher.Send(new GetEmployeeCycleTimeWorkItemsQuery(id, firstDay, lastDay), cancellationToken);

        return result.IsFailure
            ? BadRequest(result.ToBadRequestObject(HttpContext))
            : Ok(result.Value);
    }
}
