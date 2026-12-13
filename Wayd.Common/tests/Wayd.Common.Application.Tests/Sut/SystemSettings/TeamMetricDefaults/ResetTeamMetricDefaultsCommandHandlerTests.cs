using AwesomeAssertions;
using CSharpFunctionalExtensions;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Tests.Sut.SystemSettings.TeamMetricDefaults;

public class ResetTeamMetricDefaultsCommandHandlerTests
{
    private readonly Mock<ISystemSettingsStore> _store = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Guid _employeeId = Guid.NewGuid();

    private static readonly MethodologyMetricSet Scrum = new() { Methodology = Methodology.Scrum, Metrics = ["test.reset.pace"] };
    private static readonly MethodologyMetricSet Kanban = new() { Methodology = Methodology.Kanban, Metrics = ["test.reset.flow"] };

    public ResetTeamMetricDefaultsCommandHandlerTests()
    {
        _currentUser.Setup(u => u.GetUserId()).Returns("admin-1");
        _currentUser.Setup(u => u.GetEmployeeId()).Returns(_employeeId);
        _store.Setup(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
    }

    private ResetTeamMetricDefaultsCommandHandler CreateHandler() => new(_store.Object, _currentUser.Object);

    [Fact]
    public async Task Handle_DropsTheMethodologysChoiceAndKeepsTheOthers()
    {
        // Arrange
        _store.Setup(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamMetricDefaultsSettings().With(Scrum).With(Kanban));

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _store.Verify(s => s.Save(
            new TeamMetricDefaultsSettings().With(Kanban),
            EventActor.User("admin-1", _employeeId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenTheMethodologyHasNoChoice()
    {
        // Arrange
        _store.Setup(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamMetricDefaultsSettings().With(Kanban));

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _store.Verify(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReturnsTheStoresFailure()
    {
        // Arrange
        _store.Setup(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamMetricDefaultsSettings().With(Scrum));
        _store.Setup(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Another save got in first."));

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Another save got in first.");
    }
}
