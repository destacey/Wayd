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

public class RemoveProjectTaskDependencyCommandHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly RemoveProjectTaskDependencyCommandHandler _handler;
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly Mock<ILogger<RemoveProjectTaskDependencyCommandHandler>> _mockLogger = new();
    private readonly Mock<ICurrentPrincipal> _currentPrincipal = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    public RemoveProjectTaskDependencyCommandHandlerTests()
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

        _handler = new RemoveProjectTaskDependencyCommandHandler(
            _dbContext,
            _currentPrincipal.Object,
            _currentUser.Object,
            _dateTimeProvider,
            _mockLogger.Object);
    }

    /// <summary>A proposed project in the fake database with three tasks in its only stage.</summary>
    private (Project Project, ProjectTask Predecessor, ProjectTask First, ProjectTask Second) ProjectWithThreeTasks()
    {
        var project = new ProjectFaker().AsProposed(_dateTimeProvider);
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Planning"));
        project.AssignLifecycle(PpmActor.System, ProjectAncestryRoles.None, lifecycle, _dateTimeProvider.Now);
        var stageId = project.Stages.First().Id;

        ProjectTask Add(int number) => project.CreateTask(PpmActor.System, ProjectAncestryRoles.None, number, $"Task {number}", null,
            ProjectTaskType.Task, TaskStatus.NotStarted, TaskPriority.Medium, new Progress(0m), stageId, null, null, null, null).Value;
        var predecessor = Add(1);
        var first = Add(2);
        var second = Add(3);

        _dbContext.AddProject(project);
        _dbContext.AddProjectStages(project.Stages);
        _dbContext.AddProjectTasks(project.Tasks);
        return (project, predecessor, first, second);
    }

    /// <summary>The caller has a linked employee but no role on the project and no administrator grant.</summary>
    private void CallerLeadsNothing() =>
        _currentPrincipal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

    [Fact]
    public async Task Handle_ShouldRemoveDependency_WhenDependencyExists()
    {
        // Arrange
        var (project, predecessor, successor, _) = ProjectWithThreeTasks();
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor.Id);
        var command = new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        predecessor.Successors.Where(d => d.IsActive).Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenCallerDoesNotLeadTheProject()
    {
        // Arrange
        var (project, predecessor, successor, _) = ProjectWithThreeTasks();
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor.Id);
        CallerLeadsNothing();
        var command = new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        predecessor.Successors.Where(d => d.IsActive).Should().ContainSingle();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenPredecessorDoesNotExist()
    {
        // Arrange
        var (project, _, successor, _) = ProjectWithThreeTasks();
        var command = new RemoveProjectTaskDependencyCommand(project.Id, Guid.NewGuid(), successor.Id);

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
        var (project, predecessor, _, _) = ProjectWithThreeTasks();
        var command = new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, Guid.NewGuid());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not exist");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenDependencyDoesNotExist()
    {
        // Arrange
        var (project, predecessor, successor, _) = ProjectWithThreeTasks();
        var command = new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, successor.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not exist");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldAllowRemovingMultipleDependencies()
    {
        // Arrange
        var (project, predecessor, successor1, successor2) = ProjectWithThreeTasks();
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor1.Id);
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor2.Id);

        // Act
        var result1 = await _handler.Handle(new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, successor1.Id), TestContext.Current.CancellationToken);
        var result2 = await _handler.Handle(new RemoveProjectTaskDependencyCommand(project.Id, predecessor.Id, successor2.Id), TestContext.Current.CancellationToken);

        // Assert
        result1.IsSuccess.Should().BeTrue();
        result2.IsSuccess.Should().BeTrue();
        predecessor.Successors.Where(d => d.IsActive).Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(2);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
