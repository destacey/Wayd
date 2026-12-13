using AwesomeAssertions;
using Wayd.Common.Application.Kpis.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Queries;

public sealed class GetKpiMetricsQueryHandlerTests
{
    private readonly KpiTestHarness _harness = new();

    [Fact]
    public async Task Handle_ShouldListTheMetricsComputedForTheSubjectType_LeavingOutThoseOnlyPagesShow()
    {
        // Arrange
        MetricCatalogue.Register(new MetricDescriptor(
            "test.kpi-handlers.gadgets-in-progress",
            "Gadgets in progress",
            "Gadgets being made now.",
            KpiMetricKind.Count,
            MetricUnit.Sizing,
            [KpiTestHarness.Gadget.Key]));
        var handler = new GetKpiMetricsQueryHandler([_harness.Metric]);

        // Act
        var result = await handler.Handle(new GetKpiMetricsQuery(KpiTestHarness.Gadget.Key.ToUpperInvariant()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var metric = result.Value.Should().ContainSingle().Subject;
        metric.Code.Should().Be(FakeKpiMetric.Cycle.Code);
        metric.Unit.Should().Be("days");
        metric.Direction.Should().Be(KpiTargetDirection.Decrease);
        metric.Kind.Should().Be(KpiMetricKind.Duration);
        metric.SupportedWindows.Should().Equal(KpiWindowKind.Cumulative, KpiWindowKind.Rolling);
        metric.DefaultWindow.Kind.Should().Be(KpiWindowKind.Rolling);
        metric.DefaultWindow.RollingCount.Should().Be(90);
    }

    [Fact]
    public async Task Handle_ShouldLeaveOut_AMetricNoModuleComputes()
    {
        // Arrange
        var handler = new GetKpiMetricsQueryHandler([]);

        // Act
        var result = await handler.Handle(new GetKpiMetricsQuery(KpiTestHarness.Gadget.Key), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldFail_ForAnUnregisteredSubjectType()
    {
        // Arrange
        var handler = new GetKpiMetricsQueryHandler([_harness.Metric]);

        // Act
        var result = await handler.Handle(new GetKpiMetricsQuery("test.kpi-handlers.nothing"), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.UnknownSubjectType("test.kpi-handlers.nothing"));
    }
}
