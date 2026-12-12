using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Queries;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.ProjectTasks.Queries;

public class GetCriticalPathQueryHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly GetCriticalPathQueryHandler _handler;
    private readonly TestingDateTimeProvider _dateTimeProvider;

    public GetCriticalPathQueryHandlerTests()
    {
        _dbContext = new FakeProjectPortfolioManagementDbContext();
        _dateTimeProvider = new TestingDateTimeProvider(new FakeClock(DateTime.UtcNow.ToInstant()));
        _handler = new GetCriticalPathQueryHandler(_dbContext, Mock.Of<ILogger<GetCriticalPathQueryHandler>>());
    }

    private static LocalDate Day(int day) => new(2026, 3, day);

    /// <summary>A project in the fake database with one dated task per range, numbered from 1.</summary>
    private (Project Project, ProjectTask[] Tasks) ProjectWithTasks(params (int Start, int End)[] ranges)
    {
        var project = new ProjectFaker().AsProposed(_dateTimeProvider);
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Planning"));
        project.AssignLifecycle(PpmActor.System, ProjectAncestryRoles.None, lifecycle, _dateTimeProvider.Now);
        var stageId = project.Stages.First().Id;

        var tasks = ranges
            .Select((range, i) => project.CreateTask(PpmActor.System, ProjectAncestryRoles.None, i + 1, $"Task {i + 1}", null,
                ProjectTaskType.Task, TaskStatus.NotStarted, TaskPriority.Medium, new Progress(0m), stageId,
                new FlexibleDateRange(Day(range.Start), Day(range.End)), null, null, null).Value)
            .ToArray();

        _dbContext.AddProject(project);
        _dbContext.AddProjectTasks(project.Tasks);
        return (project, tasks);
    }

    private static void Depend(Project project, ProjectTask predecessor, ProjectTask successor)
        => project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor.Id)
            .IsSuccess.Should().BeTrue();

    [Fact]
    public async Task Handle_ShouldReturnTheChainInOrder_WhenTasksDependOnEachOther()
    {
        // Arrange
        var (project, tasks) = ProjectWithTasks((11, 15), (1, 5), (6, 10), (1, 3));
        Depend(project, tasks[1], tasks[2]);
        Depend(project, tasks[2], tasks[0]);

        // Act
        var result = await _handler.Handle(new GetCriticalPathQuery(project.Key.Value), TestContext.Current.CancellationToken);

        // Assert
        result.TaskIds.Should().Equal(tasks[1].Id, tasks[2].Id, tasks[0].Id);
    }

    [Fact]
    public async Task Handle_ShouldAcceptProjectId_AsGuid()
    {
        // Arrange
        var (project, tasks) = ProjectWithTasks((1, 5), (6, 10));
        Depend(project, tasks[0], tasks[1]);

        // Act
        var result = await _handler.Handle(new GetCriticalPathQuery(project.Id.ToString()), TestContext.Current.CancellationToken);

        // Assert
        result.TaskIds.Should().Equal(tasks[0].Id, tasks[1].Id);
    }

    [Fact]
    public async Task Handle_ShouldIgnoreRemovedDependencies()
    {
        // Arrange
        var (project, tasks) = ProjectWithTasks((1, 5), (2, 10));
        Depend(project, tasks[0], tasks[1]);
        project.RemoveTaskDependency(PpmActor.System, ProjectAncestryRoles.None, tasks[0].Id, tasks[1].Id, _dateTimeProvider.Now)
            .IsSuccess.Should().BeTrue();

        // Act
        var result = await _handler.Handle(new GetCriticalPathQuery(project.Key.Value), TestContext.Current.CancellationToken);

        // Assert
        result.TaskIds.Should().Equal(tasks[1].Id);
    }

    [Fact]
    public async Task Handle_ShouldReadOnlyTheRequestedProjectsTasks()
    {
        // Arrange
        var (project, tasks) = ProjectWithTasks((1, 5));
        ProjectWithTasks((1, 20));

        // Act
        var result = await _handler.Handle(new GetCriticalPathQuery(project.Id.ToString()), TestContext.Current.CancellationToken);

        // Assert
        result.TaskIds.Should().Equal(tasks[0].Id);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyList_WhenProjectDoesNotExist()
    {
        // Arrange
        var query = new GetCriticalPathQuery("NONEXISTENT");

        // Act
        var result = await _handler.Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.TaskIds.Should().BeEmpty();
        result.CyclicTaskIds.Should().BeEmpty();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
