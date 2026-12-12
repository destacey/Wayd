using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Interfaces;
using Wayd.ProjectPortfolioManagement.Application.Common;
using Wayd.ProjectPortfolioManagement.Application.Projects;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Moq;
using NodaTime.Extensions;
using NodaTime.Testing;

using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.Projects.Commands;

public class AssignProjectLifecycleCommandHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly AssignProjectLifecycleCommandHandler _handler;
    private readonly Mock<ILogger<AssignProjectLifecycleCommandHandler>> _mockLogger;
    private readonly Mock<ICurrentPrincipal> _mockCurrentPrincipal;
    private readonly Mock<ICurrentUser> _mockCurrentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider;

    private readonly ProjectFaker _projectFaker;
    private readonly ProjectLifecycleFaker _lifecycleFaker;

    public AssignProjectLifecycleCommandHandlerTests()
    {
        _dbContext = new FakeProjectPortfolioManagementDbContext();
        _mockLogger = new Mock<ILogger<AssignProjectLifecycleCommandHandler>>();
        _dateTimeProvider = new TestingDateTimeProvider(new FakeClock(DateTime.UtcNow.ToInstant()));

        // Authorized by default so tests about assignment mechanics need not arrange membership.
        _mockCurrentPrincipal = new Mock<ICurrentPrincipal>();
        _mockCurrentPrincipal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());
        _mockCurrentPrincipal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _mockCurrentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());


        _handler = new AssignProjectLifecycleCommandHandler(_dbContext, _mockCurrentPrincipal.Object,
            _mockCurrentUser.Object, _dateTimeProvider, _mockLogger.Object);

        _projectFaker = new ProjectFaker();
        _lifecycleFaker = new ProjectLifecycleFaker();
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenProjectDoesNotExist()
    {
        // Arrange
        var command = new AssignProjectLifecycleCommand(Guid.NewGuid(), Guid.NewGuid());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenLifecycleDoesNotExist()
    {
        // Arrange
        var project = _projectFaker.AsProposed(_dateTimeProvider);
        _dbContext.AddProject(project);

        var command = new AssignProjectLifecycleCommand(project.Id, Guid.NewGuid());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldAssignLifecycle_WhenProjectAndLifecycleExist()
    {
        // Arrange
        var project = _projectFaker.AsProposed(_dateTimeProvider);
        _dbContext.AddProject(project);

        var lifecycle = _lifecycleFaker.AsActiveWithStages(("Plan", "Planning"), ("Execute", "Execution"), ("Deliver", "Delivery"));
        _dbContext.AddProjectLifecycle(lifecycle);

        var command = new AssignProjectLifecycleCommand(project.Id, lifecycle.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(lifecycle.Id);
        project.Stages.Count.Should().Be(3);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenLifecycleAlreadyAssigned()
    {
        // Arrange
        var project = _projectFaker.AsProposed(_dateTimeProvider);
        var lifecycle = _lifecycleFaker.AsActiveWithStages(("Plan", "Planning"), ("Execute", "Execution"));
        project.AssignLifecycle(PpmActor.System, ProjectAncestryRoles.None, lifecycle, _dateTimeProvider.Now);
        _dbContext.AddProject(project);

        var secondLifecycle = _lifecycleFaker.AsActiveWithStages(("Design", "Design Stage"), ("Build", "Build Stage"));
        _dbContext.AddProjectLifecycle(secondLifecycle);

        var command = new AssignProjectLifecycleCommand(project.Id, secondLifecycle.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already assigned");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenLifecycleIsNotActive()
    {
        // Arrange
        var project = _projectFaker.AsProposed(_dateTimeProvider);
        _dbContext.AddProject(project);

        var lifecycle = _lifecycleFaker.AsProposedWithStages(("Plan", "Planning"), ("Execute", "Execution"));
        _dbContext.AddProjectLifecycle(lifecycle);

        var command = new AssignProjectLifecycleCommand(project.Id, lifecycle.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("active");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportAStaleProject_WhenAnotherSaveChangedItFirst()
    {
        // Arrange
        var project = _projectFaker.AsProposed(_dateTimeProvider);
        _dbContext.AddProject(project);
        var lifecycle = _lifecycleFaker.AsActiveWithStages(("Plan", "Planning"));
        _dbContext.AddProjectLifecycle(lifecycle);
        _dbContext.SaveException = new DbUpdateConcurrencyException();

        var command = new AssignProjectLifecycleCommand(project.Id, lifecycle.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(ProjectSaves.StaleError);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldBeForbidden_WhenUserHasNoLinkedEmployee()
    {
        // Arrange — every managed PPM action must be attributable to an employee.
        _mockCurrentPrincipal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid?)null);

        var project = _projectFaker.AsProposed(_dateTimeProvider);
        _dbContext.AddProject(project);
        var lifecycle = _lifecycleFaker.AsActiveWithStages(("Plan", "Planning"));
        _dbContext.AddProjectLifecycle(lifecycle);

        var command = new AssignProjectLifecycleCommand(project.Id, lifecycle.Id);

        // Act
        var act = () => _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*isn't linked to an employee record*");
        project.ProjectLifecycleId.Should().BeNull();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
