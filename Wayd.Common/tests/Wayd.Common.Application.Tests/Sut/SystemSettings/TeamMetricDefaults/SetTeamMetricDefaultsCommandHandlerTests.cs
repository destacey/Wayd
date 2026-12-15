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
    private TeamMetricDefaultsSettings _stored = new();
    private TeamMetricDefaultsSettings? _saved;

    public SetTeamMetricDefaultsCommandHandlerTests()
    {
        TestTeamMetrics.Register();
        _currentUser.Setup(u => u.GetUserId()).Returns("admin-1");
        _currentUser.Setup(u => u.GetEmployeeId()).Returns(_employeeId);
        _store.Setup(s => s.Update(It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .Callback<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>, EventActor, CancellationToken>((change, _, _) => _saved = change(_stored))
            .ReturnsAsync(Result.Success());
    }

    private SetTeamMetricDefaultsCommandHandler CreateHandler() => new(_store.Object, _currentUser.Object);

    private void VerifyNothingSaved() =>
        _store.Verify(s => s.Update(It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()), Times.Never);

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
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(Methodology.Scrum, [TestTeamMetrics.Pace.Code]);

        // Act
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        _store.Verify(s => s.Update(
            It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(),
            EventActor.User("admin-1", _employeeId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_KeepsTheOtherMethodologysStoredChoice()
    {
        // Arrange
        var kanban = new MethodologyMetricSet { Methodology = Methodology.Kanban, Metrics = [TestTeamMetrics.Load.Code] };
        _stored = new TeamMetricDefaultsSettings().With(kanban);

        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Scrum, [TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code]),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _saved!.For(Methodology.Kanban).Should().Be(kanban);
        _saved.For(Methodology.Scrum)!.Metrics.Should().Equal(TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code);
        _saved.For(Methodology.Scrum)!.Excluded.Should().Equal(TestTeamMetrics.Age.Code);
        _store.Verify(s => s.Get<TeamMetricDefaultsSettings>(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_KeepsTheCodesOfMetricsTheCatalogueNoLongerHolds()
    {
        // Arrange
        _stored = new TeamMetricDefaultsSettings().With(new MethodologyMetricSet
        {
            Methodology = Methodology.Kanban,
            Metrics = [TestTeamMetrics.Flow.Code, "test.team-defaults.switched-off", TestTeamMetrics.Load.Code],
            Excluded = ["test.team-defaults.switched-off-left-out", TestTeamMetrics.Age.Code],
        });

        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Load.Code, TestTeamMetrics.Flow.Code]),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _saved!.For(Methodology.Kanban)!.Metrics.Should().Equal(
            TestTeamMetrics.Load.Code, "test.team-defaults.switched-off", TestTeamMetrics.Flow.Code);
        _saved.For(Methodology.Kanban)!.Excluded.Should().Equal(
            TestTeamMetrics.Age.Code, "test.team-defaults.switched-off-left-out");
    }

    [Fact]
    public async Task Handle_Fails_WhenAMetricIsUnknown()
    {
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Flow.Code, "test.team-defaults.missing"]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("'test.team-defaults.missing' is not a metric Wayd can compute.");
        VerifyNothingSaved();
    }

    [Fact]
    public async Task Handle_Fails_WhenAMetricDoesNotApplyToTheMethodology()
    {
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Flow.Code, TestTeamMetrics.Pace.Code]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Pace does not apply to Kanban teams.");
        VerifyNothingSaved();
    }

    [Fact]
    public async Task Handle_Fails_WhenAMetricIsNamedTwice()
    {
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(
            Methodology.Kanban, [TestTeamMetrics.Flow.Code, $" {TestTeamMetrics.Flow.Code.ToUpperInvariant()}"]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A default set names each metric once.");
        VerifyNothingSaved();
    }

    [Fact]
    public async Task Handle_Fails_WhenNoMetricAppliesToTeamsWithoutACadence()
    {
        // Arrange
        var command = new SetTeamMetricDefaultsCommand(Methodology.Kanban, [TestTeamMetrics.Age.Code]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A Kanban default set needs at least one metric that teams without a reporting cadence can show.");
        VerifyNothingSaved();
    }

    [Fact]
    public async Task Handle_ReturnsTheStoresFailure()
    {
        // Arrange
        _store.Setup(s => s.Update(It.IsAny<Func<TeamMetricDefaultsSettings, TeamMetricDefaultsSettings>>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("These settings were changed by someone else while you were editing."));

        // Act
        var result = await CreateHandler().Handle(
            new SetTeamMetricDefaultsCommand(Methodology.Scrum, [TestTeamMetrics.Pace.Code]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("These settings were changed by someone else while you were editing.");
    }
}
