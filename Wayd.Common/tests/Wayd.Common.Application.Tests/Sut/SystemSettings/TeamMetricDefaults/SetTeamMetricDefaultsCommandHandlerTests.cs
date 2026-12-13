using AwesomeAssertions;
using CSharpFunctionalExtensions;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Tests.Sut.SystemSettings.TeamMetricDefaults;

public class SetTeamMetricDefaultsCommandHandlerTests
{
    private readonly Mock<ISystemSettingsStore> _store = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Guid _employeeId = Guid.NewGuid();
    private TeamMetricDefaultsSettings? _saved;

    public SetTeamMetricDefaultsCommandHandlerTests()
    {
        TestTeamMetrics.Register();
        _currentUser.Setup(u => u.GetUserId()).Returns("admin-1");
        _currentUser.Setup(u => u.GetEmployeeId()).Returns(_employeeId);
        _store.Setup(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamMetricDefaultsSettings());
        _store.Setup(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .Callback<TeamMetricDefaultsSettings, EventActor, CancellationToken>((values, _, _) => _saved = values)
            .ReturnsAsync(Result.Success());
    }

    private SetTeamMetricDefaultsCommandHandler CreateHandler() => new(_store.Object, _currentUser.Object);

    [Fact]
    public async Task Handle_SavesTheChosenMetricsInOrderAndLeavesOutTheRest()
    {
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(Methodology.Kanban, [" TEST.team-defaults.age ", TestTeamMetrics.Flow.Code]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _saved.Should().NotBeNull();
        _saved!.Methodologies.Should().ContainSingle().Which.Should().Be(new MethodologyMetricSet
        {
            Methodology = Methodology.Kanban,
            Metrics = [TestTeamMetrics.Age.Code, TestTeamMetrics.Flow.Code],
            Excluded = [TestTeamMetrics.Load.Code],
        });
    }

    [Fact]
    public async Task Handle_SavesAsTheCurrentUser()
    {
        // Act
        await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Scrum, [TestTeamMetrics.Pace.Code]), TestContext.Current.CancellationToken);

        // Assert
        _store.Verify(s => s.Save(
            It.IsAny<TeamMetricDefaultsSettings>(),
            EventActor.User("admin-1", _employeeId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_KeepsTheOtherMethodologysChoice()
    {
        // Arrange
        var kanban = new MethodologyMetricSet { Methodology = Methodology.Kanban, Metrics = ["test.team-defaults.switched-off"] };
        _store.Setup(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamMetricDefaultsSettings().With(kanban));

        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Scrum, [TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code]),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _saved!.For(Methodology.Kanban).Should().Be(kanban);
        _saved.For(Methodology.Scrum)!.Metrics.Should().Equal(TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code);
        _saved.For(Methodology.Scrum)!.Excluded.Should().Equal(TestTeamMetrics.Age.Code);
    }

    [Fact]
    public async Task Handle_Fails_WhenAMetricIsUnknown()
    {
        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Flow.Code, "test.team-defaults.missing"]),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("'test.team-defaults.missing' is not a metric Wayd can compute.");
        _store.Verify(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_Fails_WhenAMetricDoesNotApplyToTheMethodology()
    {
        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code]),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Pace does not apply to Kanban teams.");
        _store.Verify(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReturnsTheStoresFailure()
    {
        // Arrange
        _store.Setup(s => s.Save(It.IsAny<TeamMetricDefaultsSettings>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("A default set holds at least 1 metric."));

        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Kanban, []), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A default set holds at least 1 metric.");
    }
}
