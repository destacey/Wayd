using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Application.Common;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.ProjectTasks.Commands;

public class AddProjectTaskDependencyCommandHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly AddProjectTaskDependencyCommandHandler _handler;
    private readonly Mock<ILogger<AddProjectTaskDependencyCommandHandler>> _mockLogger = new();
    private readonly Mock<ICurrentPrincipal> _currentPrincipal = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider;

    public AddProjectTaskDependencyCommandHandlerTests()
    {
        _dbContext = new FakeProjectPortfolioManagementDbContext();
        _dateTimeProvider = new TestingDateTimeProvider(new FakeClock(DateTime.UtcNow.ToInstant()));

        _currentUser.Setup(u => u.GetUserId()).Returns("user-1");
        _currentPrincipal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());
        // Authorized through the administrator grant unless a test takes it away.
        _currentPrincipal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new AddProjectTaskDependencyCommandHandler(
            _dbContext,
            _currentPrincipal.Object,
            _currentUser.Object,
            _mockLogger.Object);
    }

    /// <summary>A proposed project in the fake database with two tasks in its only stage.</summary>
    private (Project Project, ProjectTask First, ProjectTask Second) ProjectWithTwoTasks()
    {
        var project = new ProjectFaker().AsProposed(_dateTimeProvider);
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Planning"));
        project.AssignLifecycle(PpmActor.System, ProjectAncestryRoles.None, lifecycle, _dateTimeProvider.Now);
        var stageId = project.Stages.First().Id;

        ProjectTask Add(int number) => project.CreateTask(PpmActor.System, ProjectAncestryRoles.None, number, $"Task {number}", null,
            ProjectTaskType.Task, TaskStatus.NotStarted, TaskPriority.Medium, new Progress(0m), stageId, null, null, null, null).Value;
        var first = Add(1);
        var second = Add(2);

        _dbContext.AddProject(project);
        _dbContext.AddProjectStages(project.Stages);
        _dbContext.AddProjectTasks(project.Tasks);
        return (project, first, second);
    }

    /// <summary>The caller has a linked employee but no role on the project and no administrator grant.</summary>
    private void CallerLeadsNothing() =>
        _currentPrincipal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

    [Fact]
    public async Task Handle_ShouldAddDependency_WhenBothTasksExist()
    {
        // Arrange
        var (project, predecessor, successor) = ProjectWithTwoTasks();
        var command = new AddProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        predecessor.Successors.Should().ContainSingle().Which.SuccessorId.Should().Be(successor.Id);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenCallerDoesNotLeadTheProject()
    {
        // Arrange
        var (project, predecessor, successor) = ProjectWithTwoTasks();
        CallerLeadsNothing();
        var command = new AddProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        predecessor.Successors.Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenPredecessorDoesNotExist()
    {
        // Arrange
        var (project, _, successor) = ProjectWithTwoTasks();
        var command = new AddProjectTaskDependencyCommand(project.Id, Guid.NewGuid(), successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Predecessor task");
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenSuccessorDoesNotExist()
    {
        // Arrange
        var (project, predecessor, _) = ProjectWithTwoTasks();
        var command = new AddProjectTaskDependencyCommand(project.Id, predecessor.Id, Guid.NewGuid());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Successor task");
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTasksAreInDifferentProjects()
    {
        // Arrange
        var (project, predecessor, _) = ProjectWithTwoTasks();
        var (_, _, otherProjectsTask) = ProjectWithTwoTasks();
        var command = new AddProjectTaskDependencyCommand(project.Id, predecessor.Id, otherProjectsTask.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Successor task not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTaskDependsOnItself()
    {
        // Arrange
        var (project, task, _) = ProjectWithTwoTasks();
        var command = new AddProjectTaskDependencyCommand(project.Id, task.Id, task.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("itself");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenDependencyAlreadyExists()
    {
        // Arrange
        var (project, predecessor, successor) = ProjectWithTwoTasks();
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor.Id);
        var command = new AddProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already exists");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
