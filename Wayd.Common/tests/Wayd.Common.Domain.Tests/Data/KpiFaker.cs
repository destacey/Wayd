using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.TestData.Core;

namespace Wayd.Common.Domain.Tests.Data;

/// <summary>
/// An active, manual KPI on a test subject, aiming to raise a baseline of 10 to 20, with no measurements.
/// </summary>
public sealed class KpiFaker : PrivateConstructorFaker<Kpi>
{
    /// <summary>The subject type every faked KPI is on, registered when the faker is built.</summary>
    public static readonly KpiSubjectTypeDescriptor TestSubject = new("test.kpis.subject", "Gadget", "Gadget");

    /// <summary>A duration metric on <see cref="TestSubject"/>, cumulative or rolling, registered when the faker is built.</summary>
    public static readonly KpiMetricDescriptor TestMetric = new(
        new MetricDescriptor(
            "test.kpis.cycle-time",
            "Gadget cycle time",
            "Median days a gadget takes.",
            KpiMetricKind.Duration,
            MetricUnit.Fixed("days"),
            [TestSubject.Key]),
        KpiTargetDirection.Decrease,
        [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));

    /// <summary>
    /// A duration metric on <see cref="TestSubject"/> measured over a sample of items, taking the average of every
    /// item by default; registered when the faker is built.
    /// </summary>
    public static readonly KpiMetricDescriptor SampledMetric = new(
        new MetricDescriptor(
            "test.kpis.sampled-cycle-time",
            "Sampled gadget cycle time",
            "Days a gadget takes, averaged or as the median.",
            KpiMetricKind.Duration,
            MetricUnit.Fixed("days"),
            [TestSubject.Key],
            defaultSampling: KpiSampling.AverageOfAll),
        KpiTargetDirection.Decrease,
        [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));

    /// <summary>
    /// A metric on <see cref="TestSubject"/> that records' pages show but no KPI is computed from; registered when the
    /// faker is built.
    /// </summary>
    public static readonly MetricDescriptor PageOnlyMetric = new(
        "test.kpis.gadgets-in-progress",
        "Gadgets in progress",
        "Gadgets being made now.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [TestSubject.Key]);

    public KpiFaker()
    {
        KpiSubjectTypes.Register(TestSubject);
        KpiMetrics.Register(TestMetric, SampledMetric);
        MetricCatalogue.Register(PageOnlyMetric);

        RuleFor(x => x.Id, f => f.Random.Guid());
        RuleFor(x => x.Key, f => f.Random.Int(1, 10000));
        RuleFor(x => x.SubjectType, TestSubject.Key);
        RuleFor(x => x.SubjectId, f => f.Random.Guid());
        RuleFor(x => x.Name, f => f.Commerce.ProductName());
        RuleFor(x => x.Direction, KpiTargetDirection.Increase);
        RuleFor("_baselineValue", _ => (double?)10);
        RuleFor("_targetKind", _ => KpiTargetKind.Absolute);
        RuleFor("_targetValue", _ => 20d);
        RuleFor(x => x.Source, KpiSource.Manual);
        RuleFor(x => x.ExpressedAs, KpiExpressedAs.Value);
        RuleFor(x => x.Status, KpiStatus.Active);
        RuleFor(x => x.Order, 0);
        // A KPI as loaded with its checkpoint plan, which every plan and goal change needs.
        RuleFor("_checkpoints", _ => new List<KpiCheckpoint>());
    }
}

public static class KpiFakerExtensions
{
    /// <summary>A KPI as a query that did not include its checkpoint plan loads it.</summary>
    public static KpiFaker WithUnloadedCheckpoints(this KpiFaker faker)
    {
        faker.RuleFor("_checkpoints", _ => (List<KpiCheckpoint>?)null);
        return faker;
    }

    public static KpiFaker WithSubjectId(this KpiFaker faker, Guid subjectId)
    {
        faker.RuleFor(x => x.SubjectId, subjectId);
        return faker;
    }

    public static KpiFaker WithDirection(this KpiFaker faker, KpiTargetDirection direction)
    {
        faker.RuleFor(x => x.Direction, direction);
        return faker;
    }

    public static KpiFaker WithBaseline(this KpiFaker faker, KpiBaseline baseline)
    {
        faker.RuleFor("_baselineValue", _ => baseline.Value);
        faker.RuleFor("_baselineWindowStart", _ => baseline.Window?.Start);
        faker.RuleFor("_baselineWindowEnd", _ => baseline.Window?.End);
        return faker;
    }

    public static KpiFaker WithTarget(this KpiFaker faker, KpiTarget target)
    {
        faker.RuleFor("_targetKind", _ => target.Kind);
        faker.RuleFor("_targetValue", _ => target.Value);
        return faker;
    }

    public static KpiFaker WithAtRisk(this KpiFaker faker, KpiAtRiskThreshold? atRisk)
    {
        faker.RuleFor("_atRiskKind", _ => atRisk?.Kind);
        faker.RuleFor("_atRiskValue", _ => atRisk?.Value);
        return faker;
    }

    public static KpiFaker WithStatus(this KpiFaker faker, KpiStatus status)
    {
        faker.RuleFor(x => x.Status, status);
        return faker;
    }

    public static KpiFaker WithOrder(this KpiFaker faker, int order)
    {
        faker.RuleFor(x => x.Order, order);
        return faker;
    }

    public static KpiFaker WithWindow(this KpiFaker faker, KpiMeasurementWindow window)
    {
        faker.RuleFor("_windowKind", _ => window.Kind);
        faker.RuleFor("_windowAnchorDate", _ => window.AnchorDate);
        faker.RuleFor("_windowRollingCount", _ => window.RollingCount);
        faker.RuleFor("_windowRollingUnit", _ => window.RollingUnit);
        return faker;
    }

    /// <summary>A KPI whose values are computed from <paramref name="metric"/>, or entered by hand when it is null.</summary>
    public static KpiFaker WithMetric(this KpiFaker faker, KpiMetricSource? metric)
    {
        faker.RuleFor(x => x.Source, metric is null ? KpiSource.Manual : KpiSource.Metric);
        faker.RuleFor("_metricCode", _ => metric?.MetricCode);
        faker.RuleFor("_snapshotFrequency", _ => metric?.Schedule.Frequency);
        faker.RuleFor("_snapshotWeekday", _ => metric?.Schedule.Weekday);
        faker.RuleFor("_sampleStatistic", _ => metric?.Sampling?.Statistic);
        faker.RuleFor("_samplePercentile", _ => metric?.Sampling?.Percentile);
        faker.RuleFor("_sampleOutlierMethod", _ => metric?.Sampling?.OutlierMethod);
        return faker;
    }
}
