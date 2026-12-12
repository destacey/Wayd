using AwesomeAssertions;
using Wayd.Common.Application.Exceptions;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Attachments;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Enums.StrategicManagement;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Application.Projects.Validators;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;
using Moq;
using NodaTime.Extensions;
using NodaTime.Testing;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.Projects.Commands;

public class CreateProjectCommandHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext;
    private readonly CreateProjectCommandHandler _handler;
    private readonly Mock<ILogger<CreateProjectCommandHandler>> _mockLogger;
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly Mock<ICurrentUser> _mockCurrentUser;
    private readonly Mock<IMarkdownAttachments> _markdownAttachments = new();
    private readonly string _actorUserId = Guid.NewGuid().ToString();
    private readonly Guid _actorEmployeeId = Guid.NewGuid();

    public CreateProjectCommandHandlerTests()
    {
        _dbContext = new FakeProjectPortfolioManagementDbContext();
        _mockLogger = new Mock<ILogger<CreateProjectCommandHandler>>();
        _dateTimeProvider = new TestingDateTimeProvider(new FakeClock(DateTime.UtcNow.ToInstant()));

        _mockCurrentUser = new Mock<ICurrentUser>();
        _mockCurrentUser.Setup(u => u.GetUserId()).Returns(_actorUserId);
        _mockCurrentUser.Setup(u => u.GetEmployeeId()).Returns(_actorEmployeeId);

        // Passes the text through unchanged unless a test says otherwise.
        _markdownAttachments
            .Setup(a => a.CopyForeign(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<IReadOnlyList<string?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, Guid? _, IReadOnlyList<string?> markdown, CancellationToken _) => markdown);

        _handler = new CreateProjectCommandHandler(_dbContext, _mockLogger.Object, _dateTimeProvider, _mockCurrentUser.Object, _markdownAttachments.Object);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenExpenditureCategoryNotFound()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        _dbContext.AddPortfolio(portfolio);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), 999,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Expenditure Category not found.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenExpenditureCategoryNotActive()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateProposed();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Expenditure Category is not active.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenPortfolioNotFound()
    {
        // Arrange
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddExpenditureCategory(expenditureCategory);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, Guid.NewGuid(), null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Portfolio not found.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldCreateProject_WithoutLifecycle()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Key.Should().NotBeNull();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldAttachAStrategicTheme_WhenItIsActive()
    {
        // Arrange
        var (portfolio, command) = CommandWithTheme(StrategicThemeState.Active, out var theme);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        portfolio.Projects.Should().ContainSingle()
            .Which.StrategicThemeTags.Should().ContainSingle(t => t.StrategicThemeId == theme.Id);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Theory]
    [InlineData(StrategicThemeState.Proposed)]
    [InlineData(StrategicThemeState.Archived)]
    public async Task Handle_ShouldFail_WhenAStrategicThemeIsNotActive(StrategicThemeState state)
    {
        // Arrange
        var (portfolio, command) = CommandWithTheme(state, out _);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("One or more Strategic Themes are not active.");
        portfolio.Projects.Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    /// <summary>A valid command for a new project in an active portfolio, tagged with one theme in the given state.</summary>
    private (Domain.Models.ProjectPortfolio Portfolio, CreateProjectCommand Command) CommandWithTheme(
        StrategicThemeState state, out Domain.Models.StrategicTheme theme)
    {
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        theme = new StrategicThemeFaker().WithState(state).Generate();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _dbContext.AddPpmStrategicTheme(theme);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, [theme.Id]);

        return (portfolio, command);
    }

    [Fact]
    public async Task Handle_ShouldCreateTheProjectWithCopiedImages_AndClaimThemForIt()
    {
        // Arrange — the project does not exist yet, so copies are made with no owner and claimed once it does.
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _markdownAttachments
            .Setup(a => a.CopyForeign("ppm.project", null, It.Is<IReadOnlyList<string?>>(m => m.SequenceEqual(new[] { "Description", "Case", null })), It.IsAny<CancellationToken>()))
            .ReturnsAsync(["![](/api/attachments/copy)", "Case", null]);
        var claimedBeforeSave = false;
        _markdownAttachments
            .Setup(a => a.Claim(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<IReadOnlyList<string?>>(), It.IsAny<CancellationToken>()))
            .Callback(() => claimedBeforeSave = _dbContext.SaveChangesCallCount == 0)
            .Returns(Task.CompletedTask);

        var command = new CreateProjectCommand(
            "Test Project", "Description", "Case", null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var project = portfolio.Projects.Single();
        project.Description.Should().Be("![](/api/attachments/copy)");
        _markdownAttachments.Verify(a => a.Claim(
            "ppm.project",
            result.Value.Id,
            It.Is<IReadOnlyList<string?>>(m => m.SequenceEqual(new[] { "![](/api/attachments/copy)", "Case", null })),
            It.IsAny<CancellationToken>()), Times.Once);
        claimedBeforeSave.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFailWithTheImageConflict_WhenAnImageChangedDuringTheSave()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _markdownAttachments
            .Setup(a => a.Claim(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<IReadOnlyList<string?>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException("claimed elsewhere"));

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(CreateProjectCommandHandler.ImageConflictError);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldThrowKeyTakenConflict_WhenAnotherProjectSavedTheKeyFirst()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _dbContext.SaveException = SaveFailures.UniqueKey();

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, null, null, null, null, null, null);

        // Act
        var act = () => _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ConflictException>()).WithMessage(ProjectKeyValidator.KeyTakenError);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldCreateProject_WithLifecycle()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(
            ("Plan", "Planning stage"),
            ("Execute", "Execution stage"),
            ("Deliver", "Delivery stage"));
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _dbContext.AddProjectLifecycle(lifecycle);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, lifecycle.Id, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Key.Should().NotBeNull();
        _dbContext.SaveChangesCallCount.Should().Be(1);

        var project = portfolio.Projects.First();
        project.ProjectLifecycleId.Should().Be(lifecycle.Id);
        project.Stages.Should().HaveCount(3);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenLifecycleNotFound()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, Guid.NewGuid(), null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Project Lifecycle not found.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
        portfolio.Projects.Should().BeEmpty();
        _markdownAttachments.Verify(a => a.CopyForeign(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<IReadOnlyList<string?>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenLifecycleNotActive()
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().AsActive(_dateTimeProvider);
        var expenditureCategory = new ExpenditureCategoryFaker().GenerateActive();
        var lifecycle = new ProjectLifecycleFaker().AsProposedWithStages(
            ("Plan", "Planning stage"));
        _dbContext.AddPortfolio(portfolio);
        _dbContext.AddExpenditureCategory(expenditureCategory);
        _dbContext.AddProjectLifecycle(lifecycle);

        var command = new CreateProjectCommand(
            "Test Project", "Description", null, null, new ProjectKey("TEST"), expenditureCategory.Id,
            null, portfolio.Id, null, lifecycle.Id, null, null, null, null, null);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Only active lifecycles");
        _dbContext.SaveChangesCallCount.Should().Be(0);
        portfolio.Projects.Should().BeEmpty();
        _markdownAttachments.Verify(a => a.CopyForeign(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<IReadOnlyList<string?>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
