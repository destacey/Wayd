using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>
/// Computes a metric-sourced KPI's values again: one measurement, or every value Wayd computed when
/// <paramref name="MeasurementId"/> is null. Values entered by hand and corrected values are left alone. A value the
/// metric no longer has is removed.
/// </summary>
/// <remarks>
/// When a final value would change and <paramref name="Confirm"/> is false, nothing is changed: the result lists what
/// would, so the caller can show the old and new values and ask again with <paramref name="Confirm"/> set.
/// </remarks>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="MeasurementId">The measurement to recalculate, or null for every computed value.</param>
/// <param name="Confirm">Whether the caller confirmed replacing final values.</param>
public sealed record RecalculateKpiMeasurementsCommand(string SubjectType, Guid SubjectId, Guid KpiId, Guid? MeasurementId, bool Confirm)
    : ICommand<KpiRecalculation>, IRequireLinkedEmployee;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class RecalculateKpiMeasurementsCommandValidator : CustomValidator<RecalculateKpiMeasurementsCommand>
{
    public RecalculateKpiMeasurementsCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.KpiId).NotEmpty();
        RuleFor(c => c.MeasurementId).NotEqual(Guid.Empty);
    }
}

/// <summary>Computes the values again and, unless a final value needs confirming, replaces them and saves.</summary>
public sealed class RecalculateKpiMeasurementsCommandHandler(KpiCommandScope scope, KpiSnapshotter snapshotter)
    : ICommandHandler<RecalculateKpiMeasurementsCommand, KpiRecalculation>
{
    private readonly KpiCommandScope _scope = scope;
    private readonly KpiSnapshotter _snapshotter = snapshotter;

    public async Task<Result<KpiRecalculation>> Handle(RecalculateKpiMeasurementsCommand command, CancellationToken cancellationToken)
    {
        var loaded = await _scope.KpiForManaging(command.SubjectType, command.SubjectId, command.KpiId, withMeasurements: true, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<KpiRecalculation>(loaded.Error);

        var kpi = loaded.Value;
        if (kpi.Status == KpiStatus.Closed)
            return Result.Failure<KpiRecalculation>(KpiErrors.KpiClosed);

        if (kpi.Metric is null)
            return Result.Failure<KpiRecalculation>(KpiErrors.NotMetricSourced);

        List<KpiMeasurement> targets;
        var skippedCorrected = 0;
        if (command.MeasurementId is { } measurementId)
        {
            var measurement = kpi.Measurements.FirstOrDefault(m => m.Id == measurementId);
            if (measurement is null)
                return Result.Failure<KpiRecalculation>(KpiAccessErrors.NotFound);

            var refusal = measurement.Source switch
            {
                KpiMeasurementSource.Manual => KpiErrors.MeasurementNotComputed,
                KpiMeasurementSource.Corrected => KpiErrors.MeasurementCorrected,
                _ => null,
            };
            if (refusal is not null)
                return Result.Failure<KpiRecalculation>(refusal);

            targets = [measurement];
        }
        else
        {
            targets = [.. kpi.Measurements.Where(m => m.Source == KpiMeasurementSource.System).OrderBy(m => m.PeriodEnd)];
            skippedCorrected = kpi.Measurements.Count(m => m.Source == KpiMeasurementSource.Corrected);
        }

        var clock = await _snapshotter.Clock(cancellationToken);
        var computed = new List<(KpiMeasurement Measurement, KpiComputedValue? Value)>(targets.Count);
        foreach (var measurement in targets)
        {
            var result = await _snapshotter.Compute(kpi, measurement.PeriodEnd, cancellationToken);
            if (result.IsFailure)
                return Result.Failure<KpiRecalculation>(result.Error);
            computed.Add((measurement, result.Value.Value));
        }

        var changes = computed
            .Select(c => new KpiRecalculationChange(c.Measurement.Id, c.Measurement.PeriodStart, c.Measurement.PeriodEnd, c.Measurement.State, c.Measurement.Value, c.Value?.Value))
            .ToList();

        var needsConfirmation = changes.Any(c => c.State == KpiMeasurementState.Final && c.NewValue != c.PreviousValue);
        if (needsConfirmation && !command.Confirm)
            return new KpiRecalculation(false, true, changes, skippedCorrected);

        foreach (var (measurement, value) in computed)
        {
            var recalculated = kpi.RecalculateMeasurement(
                measurement.Id, value, clock.IsSettled(measurement.PeriodEnd), replaceFinal: true, clock.Today, _scope.Actor, _scope.Now);
            if (recalculated.IsFailure)
                return Result.Failure<KpiRecalculation>(recalculated.Error);
        }

        if (computed.Count > 0)
        {
            var saved = await _scope.SaveTouchingKpi(kpi, cancellationToken);
            if (saved.IsFailure)
                return Result.Failure<KpiRecalculation>(saved.Error);
        }

        return new KpiRecalculation(true, needsConfirmation, changes, skippedCorrected);
    }
}

/// <summary>
/// What a recalculation changed, or would change when it waits for confirmation.
/// </summary>
/// <param name="Applied">Whether the values were replaced.</param>
/// <param name="RequiresConfirmation">Whether a final value changes, which must be confirmed before it is replaced.</param>
/// <param name="Changes">Every value recalculated, earliest first.</param>
/// <param name="SkippedCorrected">How many corrected values were left alone.</param>
public sealed record KpiRecalculation(bool Applied, bool RequiresConfirmation, IReadOnlyList<KpiRecalculationChange> Changes, int SkippedCorrected);

/// <summary>
/// One value as a recalculation found it.
/// </summary>
/// <param name="MeasurementId">The measurement's id.</param>
/// <param name="PeriodStart">The first day it covers.</param>
/// <param name="PeriodEnd">The day it is taken as of.</param>
/// <param name="State">Whether it was provisional or final before.</param>
/// <param name="PreviousValue">The value before.</param>
/// <param name="NewValue">The value now, or null when the metric has none and the measurement is removed.</param>
public sealed record KpiRecalculationChange(
    Guid MeasurementId,
    LocalDate PeriodStart,
    LocalDate PeriodEnd,
    KpiMeasurementState? State,
    double PreviousValue,
    double? NewValue);
