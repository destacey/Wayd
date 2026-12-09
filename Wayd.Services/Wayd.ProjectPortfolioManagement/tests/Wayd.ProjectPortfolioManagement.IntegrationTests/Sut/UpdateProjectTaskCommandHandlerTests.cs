using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Common.Models;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="UpdateProjectTaskCommandHandler"/> against a real SQL Server container.
/// Setting a task's deliverables loads only that task's links and the named deliverables; a filter that loaded
/// too little would silently keep or drop links, which the in-memory fake cannot show.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class UpdateProjectTaskCommandHandlerTests
{
    private readonly SqlServerDbContextFixture _fixture;

    public UpdateProjectTaskCommandHandlerTests(SqlServerDbContextFixture fixture)
    {
        _fixture = fixture;
    }

    private static UpdateProjectTaskCommand Unchanged(Domain.Models.ProjectTask task, List<Guid>? deliverableIds) =>
        new(task.Id, task.Name, task.Description, task.Status, task.Priority, task.Progress,
            task.ParentId ?? task.ProjectStageId, task.PlannedDateRange, task.PlannedDate, task.EstimatedEffortHours, null, deliverableIds);

    private async Task<List<(Guid DeliverableId, Guid TaskId)>> Links(CancellationToken ct)
    {
        await using var verify = _fixture.CreateContext();
        var links = await verify.ProjectDeliverableTasks
            .Select(l => new { l.ProjectDeliverableId, l.ProjectTaskId })
            .ToListAsync(ct);
        return [.. links.Select(l => (l.ProjectDeliverableId, l.ProjectTaskId))];
    }

    private static UpdateProjectTaskCommandHandler HandlerFor(WaydDbContext context, Guid employeeId) =>
        new(context, PpmLeader.Principal(employeeId), PpmAdministrator.User(), NullLogger<UpdateProjectTaskCommandHandler>.Instance, ActiveProjectWithDeliverable.Clock());

    /// <summary>Assigns the employee to Build, as saved by production code.</summary>
    private async Task AssignBuildTo(ProposedProjectWithLinkedPlan plan, Guid employeeId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var project = await context.Projects
            .Include(p => p.Tasks).ThenInclude(t => t.Roles)
            .SingleAsync(p => p.Id == plan.ProjectId, ct);
        var build = project.Tasks.Single(t => t.Id == plan.BuildId);
        project.UpdateTask(PpmActor.System, ProjectAncestryRoles.None, build.Id, build.Name, build.Description, build.Status, build.Priority,
            build.Progress, build.ParentId ?? build.ProjectStageId, build.PlannedDateRange, build.PlannedDate, build.EstimatedEffortHours,
            new Dictionary<TaskRole, HashSet<Guid>> { [TaskRole.Assignee] = [employeeId] }, SqlServerDbContextFixture.FixedNow)
            .IsSuccess.Should().BeTrue();
        await context.SaveChangesAsync(ct);
    }

    [Fact]
    public async Task Handle_RenamesTheTask_WhenTheCallerLeadsOnlyThroughThePortfolio()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var build = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.BuildId, ct);
            result = await HandlerFor(context, plan.EmployeeId).Handle(Unchanged(build, null) with { Name = "Build it" }, ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTasks.SingleAsync(t => t.Id == plan.BuildId, ct)).Name.Should().Be("Build it");
    }

    [Fact]
    public async Task Handle_ChangesStatusAndProgress_WhenTheCallerIsTheTasksAssigneeAndLeadsNothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        await AssignBuildTo(plan, plan.EmployeeId, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var build = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.BuildId, ct);
            result = await HandlerFor(context, plan.EmployeeId).Handle(
                Unchanged(build, null) with { Status = Domain.Enums.TaskStatus.InProgress, Progress = new Progress(60m), AssigneeIds = [plan.EmployeeId] }, ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        var saved = await verify.ProjectTasks.SingleAsync(t => t.Id == plan.BuildId, ct);
        saved.Status.Should().Be(Domain.Enums.TaskStatus.InProgress);
        saved.Progress.Value.Should().Be(60m);
    }

    [Fact]
    public async Task Handle_RefusesAChangeOfName_WhenTheCallerIsTheTasksAssigneeAndLeadsNothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        await AssignBuildTo(plan, plan.EmployeeId, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var build = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.BuildId, ct);
            result = await HandlerFor(context, plan.EmployeeId).Handle(
                Unchanged(build, null) with { Name = "Renamed", AssigneeIds = [plan.EmployeeId] }, ct);
        }

        // Assert
        result.IsFailure.Should().BeTrue();
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTasks.SingleAsync(t => t.Id == plan.BuildId, ct)).Name.Should().Be("Build");
    }

    [Fact]
    public async Task Handle_WithDeliverableIds_ReplacesThatTasksLinksAlone()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        await using var context = _fixture.CreateContext();
        var build = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.BuildId, ct);
        var handler = new UpdateProjectTaskCommandHandler(context, PpmAdministrator.Principal(Guid.NewGuid()), PpmAdministrator.User(), NullLogger<UpdateProjectTaskCommandHandler>.Instance, ActiveProjectWithDeliverable.Clock());

        // Act
        var result = await handler.Handle(Unchanged(build, [plan.ReportsId]), ct);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        (await Links(ct)).Should().BeEquivalentTo(new[]
        {
            (plan.PortalId, plan.DesignId),
            (plan.ReportsId, plan.BuildId),
        });
    }

    [Fact]
    public async Task Handle_WithoutDeliverableIds_KeepsTheTasksLinks()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        await using var context = _fixture.CreateContext();
        var build = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.BuildId, ct);
        var handler = new UpdateProjectTaskCommandHandler(context, PpmAdministrator.Principal(Guid.NewGuid()), PpmAdministrator.User(), NullLogger<UpdateProjectTaskCommandHandler>.Instance, ActiveProjectWithDeliverable.Clock());

        // Act
        var result = await handler.Handle(Unchanged(build, null), ct);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        (await Links(ct)).Should().HaveCount(3);
    }

    [Fact]
    public async Task Handle_RefusesAParentChangeThatClosesADependencyLoop()
    {
        // Arrange — under Test, Design would inherit Build → Test and so come after Build, which it precedes.
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);
        await plan.ChainDependencies(_fixture, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var design = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.DesignId, ct);
            result = await HandlerFor(context, plan.EmployeeId).Handle(Unchanged(design, null) with { ParentId = plan.TestId }, ct);
        }

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("loop");
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTasks.SingleAsync(t => t.Id == plan.DesignId, ct)).ParentId.Should().BeNull();
    }
}
