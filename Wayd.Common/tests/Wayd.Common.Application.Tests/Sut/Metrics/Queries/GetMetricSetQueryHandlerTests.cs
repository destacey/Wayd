using CSharpFunctionalExtensions;
using NodaTime;
using AwesomeAssertions;
using Wayd.Common.Application.Kpis.Dtos;
using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Metrics.Queries;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;
using Wayd.Tests.Shared.Infrastructure;
using static Wayd.Common.Application.Tests.Infrastructure.MetricSetTestHarness;

namespace Wayd.Common.Application.Tests.Sut.Metrics.Queries;

public sealed class GetMetricSetQueryHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 19, 9, 0);

    private readonly MetricSetTestHarness _harness = new();
    private readonly FakeKpisDbContext _dbContext = new();
    private readonly Mock<ISettings<SprintMetricsSettings>> _sprintMetrics = new();

    public GetMetricSetQueryHandlerTests() =>
        _sprintMetrics.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new SprintMetricsSettings { SprintWindow = 5 });

    private GetMetricSetQueryHandler CreateHandler() => new(_dbContext, _harness.Resolver, _sprintMetrics.Object);

    private async Task<Result<MetricSetDto?>> Get() =>
        await CreateHandler().Handle(new GetMetricSetQuery(Gadget.Key, _harness.SubjectId), TestContext.Current.CancellationToken);

    private void Saved(params MetricChoice[] metrics) =>
        _dbContext.AddMetricSets(MetricSet.Create(Gadget, _harness.SubjectId, [], metrics, EventActor.System, Now).Value);

    [Fact]
    public async Task Handle_ShouldReturnTheDefaultSet_WithTheMetricsDefaults_WhenNoneIsSaved()
    {
        // Arrange
        _harness.SubjectIs(canManage: true);

        // Act
        var result = await Get();

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var set = result.Value!;
        set.SubjectType.Should().Be(Gadget.Key);
        set.SubjectId.Should().Be(_harness.SubjectId);
        set.Name.Should().Be("Gadget One");
        set.Code.Should().Be("G1");
        set.CanManage.Should().BeTrue();
        set.IsDefault.Should().BeTrue();
        set.Metrics.Select(m => m.Code).Should().Equal(Velocity.Code, CycleTime.Code);

        var velocity = set.Metrics[0];
        velocity.ShowOnHome.Should().BeTrue();
        velocity.Applies.Should().BeTrue();
        velocity.Window.Should().Be(new MetricWindowDto(5, MetricWindowUnit.Periods));
        velocity.WindowIsDefault.Should().BeTrue();
        velocity.WindowSetting.Should().Be(new MetricWindowSettingDto(MetricWindowUnit.Periods, 3, 12, 5, FollowsSprintWindow: true));
        velocity.Sampling.Should().BeNull();

        var cycleTime = set.Metrics[1];
        cycleTime.Window.Should().Be(new MetricWindowDto(90, MetricWindowUnit.Days));
        cycleTime.Sampling.Should().Be(new KpiSamplingDto(KpiSampleStatistic.Average, 100, KpiOutlierMethod.Balanced));
        cycleTime.SamplingIsDefault.Should().BeTrue();
        cycleTime.Unit.Should().Be(new MetricUnitDto("days", false, false));

        set.Available.Select(m => m.Code).Should().Equal(Wip.Code);
    }

    [Fact]
    public async Task Handle_ShouldReturnTheSavedSet_WithItsChosenSettings()
    {
        // Arrange
        _harness.SubjectIs(canManage: false);
        Saved(
            new MetricChoice(CycleTime.Code, ShowOnHome: false, new MetricWindow(30, MetricWindowUnit.Days), KpiSampling.MedianOfAll),
            new MetricChoice(Wip.Code));

        // Act
        var result = await Get();

        // Assert
        var set = result.Value!;
        set.IsDefault.Should().BeFalse();
        set.CanManage.Should().BeFalse();
        set.Metrics.Select(m => m.Code).Should().Equal(CycleTime.Code, Wip.Code);

        var cycleTime = set.Metrics[0];
        cycleTime.ShowOnHome.Should().BeFalse();
        cycleTime.Window.Should().Be(new MetricWindowDto(30, MetricWindowUnit.Days));
        cycleTime.WindowIsDefault.Should().BeFalse();
        cycleTime.Sampling.Should().Be(new KpiSamplingDto(KpiSampleStatistic.Median, 100, KpiOutlierMethod.Balanced));
        cycleTime.SamplingIsDefault.Should().BeFalse();

        set.Metrics[1].Window.Should().BeNull();
        set.Metrics[1].WindowSetting.Should().BeNull();
        set.Available.Select(m => m.Code).Should().Equal(Velocity.Code);
    }

    [Fact]
    public async Task Handle_ShouldMarkASavedMetricThatNoLongerApplies_AndKeepIt()
    {
        // Arrange
        _harness.SubjectIs(applicable: [CycleTime]);
        Saved(new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));

        // Act
        var result = await Get();

        // Assert
        var set = result.Value!;
        set.Metrics.Select(m => (m.Code, m.Applies)).Should().Equal((Velocity.Code, false), (CycleTime.Code, true));
        set.Available.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldLeaveOutASavedMetricTheCatalogueNoLongerKnows()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(new MetricChoice("test.metric-sets.retired"), new MetricChoice(Wip.Code));

        // Act
        var result = await Get();

        // Assert
        result.Value!.Metrics.Select(m => m.Code).Should().Equal(Wip.Code);
    }

    [Fact]
    public async Task Handle_ShouldReturnNull_WhenTheCallerCannotReadTheRecord()
    {
        // Arrange
        _harness.SubjectIsHidden();

        // Act
        var result = await Get();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldFail_ForASubjectTypeWithNoMetricSet()
    {
        // Arrange
        var resolver = new Wayd.Common.Application.Metrics.MetricSubjectResolver([], _harness.Principal.Object);
        var handler = new GetMetricSetQueryHandler(_dbContext, resolver, _sprintMetrics.Object);

        // Act
        var result = await handler.Handle(new GetMetricSetQuery(Gadget.Key, _harness.SubjectId), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Gadget records have no metric set.");
    }
}
