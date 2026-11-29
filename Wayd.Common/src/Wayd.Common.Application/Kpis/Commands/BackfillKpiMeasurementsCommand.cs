using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>
/// Computes a metric-sourced KPI's history: one value per snapshot day from <paramref name="From"/> to the latest due,
/// skipping days already measured and days the metric has no value for.
/// </summary>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="From">The first day to compute from; a cumulative KPI starts no earlier than its anchor.</param>
public sealed record BackfillKpiMeasurementsCommand(string SubjectType, Guid SubjectId, Guid KpiId, LocalDate From)
    : ICommand<KpiSnapshotRun>, IRequireLinkedEmployee;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class BackfillKpiMeasurementsCommandValidator : CustomValidator<BackfillKpiMeasurementsCommand>
{
    public BackfillKpiMeasurementsCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.KpiId).NotEmpty();
    }
}

/// <summary>Computes the history and saves.</summary>
public sealed class BackfillKpiMeasurementsCommandHandler(KpiCommandScope scope, KpiSnapshotter snapshotter)
    : ICommandHandler<BackfillKpiMeasurementsCommand, KpiSnapshotRun>
{
    private readonly KpiCommandScope _scope = scope;
    private readonly KpiSnapshotter _snapshotter = snapshotter;

    public async Task<Result<KpiSnapshotRun>> Handle(BackfillKpiMeasurementsCommand command, CancellationToken cancellationToken)
    {
        var kpi = await _scope.KpiForManaging(command.SubjectType, command.SubjectId, command.KpiId, withMeasurements: true, cancellationToken);
        if (kpi.IsFailure)
            return Result.Failure<KpiSnapshotRun>(kpi.Error);

        if (kpi.Value.Status == KpiStatus.Closed)
            return Result.Failure<KpiSnapshotRun>(KpiErrors.KpiClosed);

        var clock = await _snapshotter.Clock(cancellationToken);
        var run = await _snapshotter.Backfill(kpi.Value, command.From, clock, _scope.Actor, cancellationToken);
        if (run.IsFailure || run.Value.Recorded == 0)
            return run;

        var saved = await _scope.SaveTouchingKpi(kpi.Value, cancellationToken);
        return saved.IsSuccess ? run : Result.Failure<KpiSnapshotRun>(saved.Error);
    }
}
