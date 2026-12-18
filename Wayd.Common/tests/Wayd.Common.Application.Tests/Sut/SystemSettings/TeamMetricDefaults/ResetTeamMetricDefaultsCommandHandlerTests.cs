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
    private TeamMetricDefaultsSettings _stored = new();
    private TeamMetricDefaultsSettings? _saved;

    private static readonly MethodologyMetricSet Scrum = new() { Methodology = Methodology.Scrum, Metrics = ["test.reset.pace"] };
    private static readonly MethodologyMetricSet Kanban = new() { Methodology = Methodology.Kanban, Metrics = ["test.reset.flow"] };

    public ResetTeamMetricDefaultsCommandHandlerTests()
    {
        _currentUser.Setup(u => u.GetUserId()).Returns("admin-1");
        _currentUser.Setup(u => u.GetEmployeeId()).Returns(_employeeId);
        _store.Setup(s => s.Update(It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .Callback<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>, EventActor, CancellationToken>((change, _, _) => _saved = change(_stored))
            .ReturnsAsync(Result.Success());
    }

    private ResetTeamMetricDefaultsCommandHandler CreateHandler() => new(_store.Object, _currentUser.Object);

    [Fact]
    public async Task Handle_DropsTheMethodologysStoredChoiceAndKeepsTheOthers()
    {
        // Arrange
        _stored = new TeamMetricDefaultsSettings().With(Scrum).With(Kanban);

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _saved.Should().Be(new TeamMetricDefaultsSettings().With(Kanban));
        _store.Verify(s => s.Update(
            It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(),
            EventActor.User("admin-1", _employeeId),
            It.IsAny<CancellationToken>()), Times.Once);
        _store.Verify(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ChangesNothing_WhenTheMethodologyHasNoChoice()
    {
        // Arrange
        _stored = new TeamMetricDefaultsSettings().With(Kanban);

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _saved.Should().Be(_stored);
    }

    [Fact]
    public async Task Handle_ReturnsTheStoresFailure()
    {
        // Arrange
        _store.Setup(s => s.Update(It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Another save got in first."));

        // Act
        var result = await CreateHandler().Handle(new ResetTeamMetricDefaultsCommand(Methodology.Scrum), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Another save got in first.");
    }
}
