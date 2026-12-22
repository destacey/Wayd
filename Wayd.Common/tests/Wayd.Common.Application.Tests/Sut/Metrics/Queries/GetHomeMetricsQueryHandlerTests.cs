using CSharpFunctionalExtensions;
using NodaTime;
using AwesomeAssertions;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Metrics.Queries;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;
using Wayd.Tests.Shared.Infrastructure;
using static Wayd.Common.Application.Tests.Infrastructure.MetricSetTestHarness;

namespace Wayd.Common.Application.Tests.Sut.Metrics.Queries;

public sealed class GetHomeMetricsQueryHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 20, 9, 0);

    private readonly MetricSetTestHarness _harness = new();
    private readonly FakeKpisDbContext _dbContext = new();
    private readonly Mock<ISettings<SprintMetricsSettings>> _sprintMetrics = new();
    private readonly Mock<IMetricCalculator> _calculator = new();
    private readonly Guid _otherId = Guid.NewGuid();
    private readonly List<(Guid SubjectId, MetricComputation Metric)> _computed = [];

    public GetHomeMetricsQueryHandlerTests()
    {
        _sprintMetrics.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new SprintMetricsSettings { SprintWindow = 5 });

        _calculator.Setup(c => c.SubjectType).Returns(Gadget.Key);
        _calculator.Setup(c => c.Computes(It.IsAny<MetricDescriptor>())).Returns(true);
        _calculator
            .Setup(c => c.Compute(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<MetricComputation>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid subjectId, IReadOnlyList<MetricComputation> metrics, CancellationToken _) =>
            {
                _computed.AddRange(metrics.Select(m => (subjectId, m)));
                return [.. metrics.Select((m, i) => MetricValue.Of(m.Metric.Code, i + 1, SizingMethod.StoryPoints, 10))];
            });
    }

    private GetHomeMetricsQueryHandler CreateHandler() =>
        new(_dbContext, _harness.Resolver, _sprintMetrics.Object, [_calculator.Object]);

    private async Task<Result<Dictionary<Guid, List<HomeMetricDto>>>> Get(params Guid[] subjectIds) =>
        await CreateHandler().Handle(
            new GetHomeMetricsQuery(Gadget.Key, subjectIds.Length == 0 ? [_harness.SubjectId] : subjectIds),
            TestContext.Current.CancellationToken);

    private void Saved(Guid subjectId, params MetricChoice[] metrics) =>
        _dbContext.AddMetricSets(MetricSet.Create(Gadget, subjectId, [], metrics, EventActor.System, Now).Value);

    private void OtherSubjectIs(IReadOnlyList<MetricDescriptor> defaultSet) =>
        _harness.SubjectType.Setup(t => t.Resolve(_otherId, It.IsAny<CancellationToken>())).ReturnsAsync(new MetricSubject(
            "Gadget Two", "G2", false, defaultSet, [CycleTime, Velocity, Wip]));

    [Fact]
    public async Task Handle_ShouldShowEveryMetricOfTheDefaultSet_InOrder_WithItsValue()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Get();

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var metrics = result.Value[_harness.SubjectId];
        metrics.Select(m => m.Metric.Code).Should().Equal(Velocity.Code, CycleTime.Code);
        metrics.Should().OnlyContain(m => m.Metric.ShowOnHome);
        metrics[0].Metric.Window.Should().Be(new MetricWindowDto(5, MetricWindowUnit.Periods));
        metrics[0].Value.Should().Be(new MetricValueDto { Code = Velocity.Code, Value = 1, SizingMethod = SizingMethod.StoryPoints, SampleSize = 10 });
        metrics[1].Value.Code.Should().Be(CycleTime.Code);
    }

    [Fact]
    public async Task Handle_ShouldShowOnlyTheSavedMetricsMarkedForHome_WithTheirChosenSettings()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(_harness.SubjectId,
            new MetricChoice(CycleTime.Code, Window: new MetricWindow(30, MetricWindowUnit.Days), Sampling: KpiSampling.MedianOfAll),
            new MetricChoice(Velocity.Code, ShowOnHome: false),
            new MetricChoice(Wip.Code));

        // Act
        var result = await Get();

        // Assert
        result.Value[_harness.SubjectId].Select(m => m.Metric.Code).Should().Equal(CycleTime.Code, Wip.Code);
        _computed.Select(c => c.Metric).Should().Equal(
            new MetricComputation(CycleTime, new MetricWindow(30, MetricWindowUnit.Days), KpiSampling.MedianOfAll),
            new MetricComputation(Wip, null, null));
    }

    [Fact]
    public async Task Handle_ShouldComputeEachRecord_FromItsOwnSet()
    {
        // Arrange
        _harness.SubjectIs();
        OtherSubjectIs(defaultSet: [Wip]);
        Saved(_harness.SubjectId, new MetricChoice(CycleTime.Code));

        // Act
        var result = await Get(_harness.SubjectId, _otherId);

        // Assert
        result.Value.Keys.Should().BeEquivalentTo([_harness.SubjectId, _otherId]);
        result.Value[_harness.SubjectId].Select(m => m.Metric.Code).Should().Equal(CycleTime.Code);
        result.Value[_otherId].Select(m => m.Metric.Code).Should().Equal(Wip.Code);
        _computed.Should().Contain((_otherId, new MetricComputation(Wip, null, null)));
    }

    [Fact]
    public async Task Handle_ShouldGiveAnEmptyList_AndComputeNothing_WhenNothingIsMarkedForHome()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(_harness.SubjectId, new MetricChoice(Wip.Code, ShowOnHome: false));

        // Act
        var result = await Get();

        // Assert
        result.Value[_harness.SubjectId].Should().BeEmpty();
        _calculator.Verify(c => c.Compute(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<MetricComputation>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldMarkAMetricThatNoLongerApplies_WithoutComputingIt()
    {
        // Arrange
        _harness.SubjectIs(applicable: [CycleTime]);
        Saved(_harness.SubjectId, new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));

        // Act
        var result = await Get();

        // Assert
        var velocity = result.Value[_harness.SubjectId][0];
        velocity.Metric.Applies.Should().BeFalse();
        velocity.Value.Value.Should().BeNull();
        _computed.Select(c => c.Metric.Metric).Should().Equal(CycleTime);
    }

    [Fact]
    public async Task Handle_ShouldLeaveOut_ARecordTheCallerCannotRead()
    {
        // Arrange
        _harness.SubjectIsHidden();
        OtherSubjectIs(defaultSet: [Wip]);

        // Act
        var result = await Get(_harness.SubjectId, _otherId);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Keys.Should().Equal(_otherId);
        _computed.Should().OnlyContain(c => c.SubjectId == _otherId);
    }

    [Fact]
    public async Task Handle_ShouldFail_ForASubjectTypeThatTakesNoMetricSet()
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(new GetHomeMetricsQuery("test.metric-sets.unknown", [_harness.SubjectId]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
