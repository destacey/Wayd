using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>Puts a corrected measurement back to the value Wayd computed.</summary>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="MeasurementId">The corrected measurement's id.</param>
public sealed record ResetKpiMeasurementCommand(string SubjectType, Guid SubjectId, Guid KpiId, Guid MeasurementId)
    : ICommand, IRequireLinkedEmployee;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class ResetKpiMeasurementCommandValidator : CustomValidator<ResetKpiMeasurementCommand>
{
    public ResetKpiMeasurementCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.KpiId).NotEmpty();
        RuleFor(c => c.MeasurementId).NotEmpty();
    }
}

/// <summary>Resets the measurement and saves.</summary>
public sealed class ResetKpiMeasurementCommandHandler(KpiCommandScope scope) : ICommandHandler<ResetKpiMeasurementCommand>
{
    private readonly KpiCommandScope _scope = scope;

    public async Task<Result> Handle(ResetKpiMeasurementCommand command, CancellationToken cancellationToken)
    {
        var kpi = await _scope.KpiForManaging(command.SubjectType, command.SubjectId, command.KpiId, withMeasurements: true, cancellationToken);
        if (kpi.IsFailure)
            return kpi;

        if (kpi.Value.Measurements.All(m => m.Id != command.MeasurementId))
            return Result.Failure(KpiAccessErrors.NotFound);

        var reset = kpi.Value.ResetMeasurement(command.MeasurementId, _scope.Actor, _scope.Now);

        return reset.IsSuccess ? await _scope.SaveTouchingKpi(kpi.Value, cancellationToken) : reset;
    }
}
