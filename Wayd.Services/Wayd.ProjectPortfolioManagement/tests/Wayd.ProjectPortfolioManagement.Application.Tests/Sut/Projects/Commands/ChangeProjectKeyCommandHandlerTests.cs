using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.ProjectPortfolioManagement.Application.Common;
using Wayd.ProjectPortfolioManagement.Application.Projects;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Application.Projects.Validators;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;
using Moq;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.Projects.Commands;

public class ChangeProjectKeyCommandHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly ChangeProjectKeyCommandHandler _handler;
    private readonly Mock<ILogger<ChangeProjectKeyCommandHandler>> _mockLogger;
    private readonly Mock<ICurrentPrincipal> _mockCurrentPrincipal;
    private readonly Mock<ICurrentUser> _mockCurrentUser = new();
    private readonly IDateTimeProvider _dateTimeProvider;

    private readonly ProjectFaker _projectFaker;

    public ChangeProjectKeyCommandHandlerTests()
    {
        _dbContext = new FakeProjectPortfolioManagementDbContext();
        _mockLogger = new Mock<ILogger<ChangeProjectKeyCommandHandler>>();
        _dateTimeProvider = new TestingDateTimeProvider(new DateTime(2025, 3, 3));

        // Authorized by default so tests about key-change mechanics need not arrange membership.
        _mockCurrentPrincipal = new Mock<ICurrentPrincipal>();
        _mockCurrentPrincipal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());
        _mockCurrentPrincipal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _mockCurrentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());


        _handler = new ChangeProjectKeyCommandHandler(
            _dbContext, _mockCurrentPrincipal.Object,
            _mockCurrentUser.Object, _mockLogger.Object, _dateTimeProvider);

        _projectFaker = new ProjectFaker();
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenProjectDoesNotExist()
    {
        // Arrange
        var command = new ChangeProjectKeyCommand(Guid.NewGuid(), new ProjectKey("NEWKEY"));

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Project not found.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldChangeProjectKey_AndCascadeToTasks_WhenProjectExists()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Set up tasks using faker (need real IDs for key cascade verification)
        var tasks = project.WithTasks(2);

        _dbContext.AddProject(project);

        var command = new ChangeProjectKeyCommand(project.Id, new ProjectKey("CHANGED"));

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Should().Be(new ProjectKey("CHANGED"));
        project.Tasks.Should().HaveCount(2);
        project.Tasks.Select(t => t.Key.Value).Should().BeEquivalentTo(["CHANGED-1", "CHANGED-2"]);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldReportAStaleProject_WhenAnotherSaveChangedItFirst()
    {
        // Arrange
        var project = _projectFaker.Generate();
        _dbContext.AddProject(project);
        _dbContext.SaveException = new DbUpdateConcurrencyException();

        var command = new ChangeProjectKeyCommand(project.Id, new ProjectKey("CHANGED"));

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(ProjectSaves.StaleError);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldThrowKeyTakenConflict_WhenAnotherProjectSavedTheKeyFirst()
    {
        // Arrange
        var project = _projectFaker.Generate();
        _dbContext.AddProject(project);
        _dbContext.SaveException = SaveFailures.UniqueKey();

        var command = new ChangeProjectKeyCommand(project.Id, new ProjectKey("CHANGED"));

        // Act
        var act = () => _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ConflictException>()).WithMessage(ProjectKeyValidator.KeyTakenError);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldBeForbidden_WhenUserHasNoLinkedEmployee()
    {
        // Arrange — every managed PPM action must be attributable to an employee.
        _mockCurrentPrincipal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid?)null);

        var project = _projectFaker.Generate();
        _dbContext.AddProject(project);
        var originalKey = project.Key;

        var command = new ChangeProjectKeyCommand(project.Id, new ProjectKey("CHANGED"));

        // Act
        var act = () => _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*isn't linked to an employee record*");
        project.Key.Should().Be(originalKey);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
