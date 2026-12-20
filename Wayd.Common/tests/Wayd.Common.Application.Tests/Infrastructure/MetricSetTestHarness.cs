using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// A subject type and metrics of its own for the metric set handlers' tests, registered in the process-wide
/// catalogues under a test subject type, so they never reach the team metric tests' <see cref="TestTeamMetrics"/>.
/// </summary>
internal sealed class MetricSetTestHarness
{
    /// <summary>The test subject type.</summary>
    public static readonly KpiSubjectTypeDescriptor Gadget = new("test.metric-sets.gadget", "Gadget", "Gadget");

    /// <summary>Takes a window of days and a sampling.</summary>
    public static readonly MetricDescriptor CycleTime = new(
        "test.metric-sets.cycle-time", "Cycle Time", "Days from start to done.", KpiMetricKind.Duration,
        MetricUnit.Fixed("days"), [Gadget.Key], defaultSampling: KpiSampling.AverageOfAll, window: MetricWindowSetting.Days(90));

    /// <summary>Takes a window of periods that follows the organization's sprint window.</summary>
    public static readonly MetricDescriptor Velocity = new(
        "test.metric-sets.velocity", "Velocity", "Work completed each period.", KpiMetricKind.Count,
        MetricUnit.Sizing, [Gadget.Key], window: MetricWindowSetting.SprintWindow);

    /// <summary>Takes no settings.</summary>
    public static readonly MetricDescriptor Wip = new(
        "test.metric-sets.wip", "Work in Progress", "Items in progress now.", KpiMetricKind.Count,
        MetricUnit.Sizing, [Gadget.Key]);

    public MetricSetTestHarness()
    {
        KpiSubjectTypes.Register(Gadget);
        MetricCatalogue.Register(CycleTime, Velocity, Wip);
        SubjectType.Setup(t => t.SubjectType).Returns(Gadget.Key);
        Principal.Setup(p => p.HasPermission(KpiSubjectAccessResolver.AdministerPermission, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Principal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync(EmployeeId);
    }

    /// <summary>The caller's employee id.</summary>
    public Guid EmployeeId { get; } = Guid.NewGuid();

    /// <summary>The record the tests read and change.</summary>
    public Guid SubjectId { get; } = Guid.NewGuid();

    public Mock<IMetricSubjectType> SubjectType { get; } = new();

    public Mock<ICurrentPrincipal> Principal { get; } = new();

    /// <summary>The resolver over <see cref="SubjectType"/> and <see cref="Principal"/>.</summary>
    public MetricSubjectResolver Resolver => new([SubjectType.Object], Principal.Object);

    /// <summary>Has the subject type answer for <see cref="SubjectId"/> with the record as given.</summary>
    public void SubjectIs(
        bool canManage = true,
        IReadOnlyList<MetricDescriptor>? defaultSet = null,
        IReadOnlyCollection<MetricDescriptor>? applicable = null) =>
        SubjectType.Setup(t => t.Resolve(SubjectId, It.IsAny<CancellationToken>())).ReturnsAsync(new MetricSubject(
            "Gadget One", "G1", canManage, defaultSet ?? [Velocity, CycleTime], applicable ?? [CycleTime, Velocity, Wip]));

    /// <summary>Has the subject type answer that the caller cannot read <see cref="SubjectId"/>.</summary>
    public void SubjectIsHidden() =>
        SubjectType.Setup(t => t.Resolve(SubjectId, It.IsAny<CancellationToken>())).ReturnsAsync((MetricSubject?)null);
}
