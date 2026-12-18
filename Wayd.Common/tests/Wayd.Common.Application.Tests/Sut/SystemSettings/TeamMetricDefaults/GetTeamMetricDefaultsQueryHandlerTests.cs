using AwesomeAssertions;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Dtos;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Tests.Sut.SystemSettings.TeamMetricDefaults;

public class GetTeamMetricDefaultsQueryHandlerTests
{
    private readonly Mock<ISettings<TeamMetricDefaultsSettings>> _settings = new();

    public GetTeamMetricDefaultsQueryHandlerTests() => TestTeamMetrics.Register();

    private GetTeamMetricDefaultsQueryHandler CreateHandler() => new(_settings.Object);

    private async Task<TeamMetricDefaultsDto> Get(TeamMetricDefaultsSettings values)
    {
        _settings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(values);
        return await CreateHandler().Handle(new GetTeamMetricDefaultsQuery(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_ReturnsEveryMethodologyInOrder()
    {
        // Arrange & Act
        var result = await Get(new TeamMetricDefaultsSettings());

        // Assert
        result.Methodologies.Select(m => m.Methodology).Should().Equal(Methodology.Scrum, Methodology.Kanban);
    }

    [Fact]
    public async Task Handle_ListsTheShippedSetThenTheRestByName_WhenNothingIsChosen()
    {
        // Arrange & Act
        var result = await Get(new TeamMetricDefaultsSettings());

        // Assert
        var kanban = result.Methodologies.Single(m => m.Methodology == Methodology.Kanban);
        kanban.IsCustomized.Should().BeFalse();
        kanban.Metrics.Select(m => (m.Code, m.Position)).Should().Equal(
            (TestTeamMetrics.Flow.Code, 1),
            (TestTeamMetrics.Load.Code, 2),
            (TestTeamMetrics.Age.Code, (int?)null));
    }

    [Fact]
    public async Task Handle_ListsTheChosenSetInItsOrder_WhenOneIsChosen()
    {
        // Arrange
        var values = new TeamMetricDefaultsSettings().With(new MethodologyMetricSet
        {
            Methodology = Methodology.Scrum,
            Metrics = [TestTeamMetrics.Age.Code, TestTeamMetrics.Pace.Code],
            Excluded = [TestTeamMetrics.Flow.Code],
        });

        // Act
        var result = await Get(values);

        // Assert
        var scrum = result.Methodologies.Single(m => m.Methodology == Methodology.Scrum);
        scrum.IsCustomized.Should().BeTrue();
        scrum.Metrics.Select(m => (m.Code, m.Position)).Should().Equal(
            (TestTeamMetrics.Age.Code, 1),
            (TestTeamMetrics.Pace.Code, 2),
            (TestTeamMetrics.Flow.Code, (int?)null));
        result.Methodologies.Single(m => m.Methodology == Methodology.Kanban).IsCustomized.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShowsAMetricThatNeedsACadenceInTheSet()
    {
        // Arrange
        var values = new TeamMetricDefaultsSettings().With(new MethodologyMetricSet
        {
            Methodology = Methodology.Kanban,
            Metrics = [TestTeamMetrics.Age.Code],
            Excluded = [TestTeamMetrics.Flow.Code, TestTeamMetrics.Load.Code],
        });

        // Act
        var result = await Get(values);

        // Assert
        var age = result.Methodologies.Single(m => m.Methodology == Methodology.Kanban).Metrics[0];
        age.Should().Be(new TeamMetricDefaultsMetricDto
        {
            Code = TestTeamMetrics.Age.Code,
            Name = "Age",
            Description = "Age of widgets.",
            RequiresCadence = true,
            Position = 1,
        });
    }

    [Fact]
    public async Task Handle_ListsTheMetricsLeftOutByName()
    {
        // Arrange
        var values = new TeamMetricDefaultsSettings().With(new MethodologyMetricSet
        {
            Methodology = Methodology.Kanban,
            Metrics = [TestTeamMetrics.Flow.Code],
            Excluded = [TestTeamMetrics.Load.Code, TestTeamMetrics.Age.Code],
        });

        // Act
        var result = await Get(values);

        // Assert
        result.Methodologies.Single(m => m.Methodology == Methodology.Kanban).Metrics
            .Select(m => m.Name).Should().Equal("Flow", "Age", "Load");
    }
}
