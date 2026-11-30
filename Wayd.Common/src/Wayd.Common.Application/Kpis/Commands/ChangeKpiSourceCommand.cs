using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>
/// Changes where an open KPI's values come from: a metric Wayd computes on a schedule, or hand entry when
/// <paramref name="Metric"/> is null. The measurements already recorded are kept.
/// </summary>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="Metric">The metric and schedule, or null to enter values by hand.</param>
/// <param name="BackfillFrom">
/// With a metric, the first day to compute history from: one value per snapshot day up to the latest due, skipping
/// days already measured. Null computes no history.
/// </param>
public sealed record ChangeKpiSourceCommand(
    string SubjectType,
    Guid SubjectId,
    Guid KpiId,
    KpiMetricSourceInput? Metric,
    LocalDate? BackfillFrom = null)
    : ICommand<KpiSnapshotRun>, IRequireLinkedEmployee;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class ChangeKpiSourceCommandValidator : CustomValidator<ChangeKpiSourceCommand>
{
    public ChangeKpiSourceCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.KpiId).NotEmpty();
        RuleFor(c => c.Metric!.MetricCode).NotEmpty().MaximumLength(KpiMetricDescriptor.CodeMaxLength).When(c => c.Metric is not null);
        RuleFor(c => c.Metric!.Frequency).IsInEnum().When(c => c.Metric is not null);
        RuleFor(c => c.BackfillFrom).Null().When(c => c.Metric is null)
            .WithMessage(KpiErrors.NotMetricSourced);
    }
}

/// <summary>Changes the source, computes any history asked for, and saves.</summary>
public sealed class ChangeKpiSourceCommandHandler(KpiCommandScope scope, KpiSnapshotter snapshotter)
    : ICommandHandler<ChangeKpiSourceCommand, KpiSnapshotRun>
{
    private readonly KpiCommandScope _scope = scope;
    private readonly KpiSnapshotter _snapshotter = snapshotter;

    public async Task<Result<KpiSnapshotRun>> Handle(ChangeKpiSourceCommand command, CancellationToken cancellationToken)
    {
        var kpi = await _scope.KpiForManaging(command.SubjectType, command.SubjectId, command.KpiId, withMeasurements: true, cancellationToken);
        if (kpi.IsFailure)
            return Result.Failure<KpiSnapshotRun>(kpi.Error);

        var changed = command.Metric is { } metric
            ? kpi.Value.UseMetric(metric.ToSource(), _scope.Actor, _scope.Now)
            : kpi.Value.UseManualSource(_scope.Actor, _scope.Now);
        if (changed.IsFailure)
            return Result.Failure<KpiSnapshotRun>(changed.Error);

        var run = KpiSnapshotRun.None;
        if (command.BackfillFrom is { } from)
        {
            var clock = await _snapshotter.Clock(cancellationToken);
            var backfilled = await _snapshotter.Backfill(kpi.Value, from, clock, _scope.Actor, cancellationToken);
            if (backfilled.IsFailure)
                return backfilled;
            run = backfilled.Value;
        }

        var saved = await _scope.SaveTouchingKpi(kpi.Value, cancellationToken);
        return saved.IsSuccess ? run : Result.Failure<KpiSnapshotRun>(saved.Error);
    }
}
