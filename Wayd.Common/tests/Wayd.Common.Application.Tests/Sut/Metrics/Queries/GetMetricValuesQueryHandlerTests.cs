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

public sealed class GetMetricValuesQueryHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 20, 9, 0);

    private readonly MetricSetTestHarness _harness = new();
    private readonly FakeKpisDbContext _dbContext = new();
    private readonly Mock<ISettings<SprintMetricsSettings>> _sprintMetrics = new();
    private readonly Mock<IMetricCalculator> _calculator = new();
    private readonly List<MetricComputation> _computed = [];

    public GetMetricValuesQueryHandlerTests()
    {
        _sprintMetrics.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new SprintMetricsSettings { SprintWindow = 5 });

        _calculator.Setup(c => c.SubjectType).Returns(Gadget.Key);
        _calculator.Setup(c => c.Computes(It.IsAny<MetricDescriptor>())).Returns(true);
        _calculator
            .Setup(c => c.Compute(_harness.SubjectId, It.IsAny<IReadOnlyList<MetricComputation>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, IReadOnlyList<MetricComputation> metrics, CancellationToken _) =>
            {
                _computed.AddRange(metrics);
                return [.. metrics.Select((m, i) => MetricValue.Of(m.Metric.Code, i + 1, SizingMethod.StoryPoints, 10))];
            });
    }

    private GetMetricValuesQueryHandler CreateHandler(params IMetricCalculator[] calculators) =>
        new(_dbContext, _harness.Resolver, _sprintMetrics.Object, calculators.Length == 0 ? [_calculator.Object] : calculators);

    private async Task<Result<List<MetricValueDto>?>> Get(GetMetricValuesQueryHandler? handler = null) =>
        await (handler ?? CreateHandler()).Handle(new GetMetricValuesQuery(Gadget.Key, _harness.SubjectId), TestContext.Current.CancellationToken);

    private void Saved(params MetricChoice[] metrics) =>
        _dbContext.AddMetricSets(MetricSet.Create(Gadget, _harness.SubjectId, [], metrics, EventActor.System, Now).Value);

    [Fact]
    public async Task Handle_ShouldComputeTheDefaultSet_InOrder_WithEachMetricsDefaults()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Get();

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value!.Select(v => v.Code).Should().Equal(Velocity.Code, CycleTime.Code);
        result.Value[0].Should().Be(new MetricValueDto { Code = Velocity.Code, Value = 1, SizingMethod = SizingMethod.StoryPoints, SampleSize = 10 });

        _computed.Should().Equal(
            new MetricComputation(Velocity, new MetricWindow(5, MetricWindowUnit.Periods), null),
            new MetricComputation(CycleTime, new MetricWindow(90, MetricWindowUnit.Days), KpiSampling.AverageOfAll));
    }

    [Fact]
    public async Task Handle_ShouldComputeTheSavedSet_WithItsChosenSettings()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(
            new MetricChoice(CycleTime.Code, Window: new MetricWindow(30, MetricWindowUnit.Days), Sampling: KpiSampling.MedianOfAll),
            new MetricChoice(Wip.Code));

        // Act
        var result = await Get();

        // Assert
        result.Value!.Select(v => v.Code).Should().Equal(CycleTime.Code, Wip.Code);
        _computed.Should().Equal(
            new MetricComputation(CycleTime, new MetricWindow(30, MetricWindowUnit.Days), KpiSampling.MedianOfAll),
            new MetricComputation(Wip, null, null));
    }

    [Fact]
    public async Task Handle_ShouldNotCompute_AMetricThatNoLongerApplies()
    {
        // Arrange
        _harness.SubjectIs(applicable: [CycleTime]);
        Saved(new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));

        // Act
        var result = await Get();

        // Assert
        result.Value!.Select(v => v.Code).Should().Equal(Velocity.Code, CycleTime.Code);
        result.Value[0].Value.Should().BeNull();
        result.Value[0].NoValueReason.Should().Be("Velocity no longer applies to Gadget One.");
        result.Value[1].Value.Should().Be(1);
        _computed.Select(c => c.Metric).Should().Equal(CycleTime);
    }

    [Fact]
    public async Task Handle_ShouldGiveNoValue_ForAMetricNoCalculatorComputes()
    {
        // Arrange
        _harness.SubjectIs();
        _calculator.Setup(c => c.Computes(It.IsAny<MetricDescriptor>())).Returns<MetricDescriptor>(m => m == CycleTime);

        // Act
        var result = await Get();

        // Assert
        result.Value![0].Value.Should().BeNull();
        result.Value[0].NoValueReason.Should().Be("Velocity is not computed for gadget records.");
        result.Value[1].Value.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldIgnoreACalculatorForAnotherSubjectType()
    {
        // Arrange
        _harness.SubjectIs();
        _calculator.Setup(c => c.SubjectType).Returns("test.metric-sets.other");

        // Act
        var result = await Get();

        // Assert
        result.Value!.Should().OnlyContain(v => v.Value == null);
        _calculator.Verify(c => c.Compute(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<MetricComputation>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldLeaveOut_ASavedMetricTheCatalogueNoLongerKnows()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(new MetricChoice("test.metric-sets.switched-off"), new MetricChoice(Wip.Code));

        // Act
        var result = await Get();

        // Assert
        result.Value!.Select(v => v.Code).Should().Equal(Wip.Code);
    }

    [Fact]
    public async Task Handle_ShouldReturnNull_AndComputeNothing_WhenTheCallerCannotReadTheRecord()
    {
        // Arrange
        _harness.SubjectIsHidden();

        // Act
        var result = await Get();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _calculator.Verify(c => c.Compute(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<MetricComputation>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
