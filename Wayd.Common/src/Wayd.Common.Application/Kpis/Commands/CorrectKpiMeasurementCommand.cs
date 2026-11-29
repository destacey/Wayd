using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>
/// Replaces a value Wayd computed with one the caller enters, keeping the computed value beside it. Recalculation
/// never replaces a corrected value; resetting it does.
/// </summary>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="MeasurementId">The computed measurement's id.</param>
/// <param name="Value">The value to record instead.</param>
/// <param name="Note">Why it was corrected.</param>
public sealed record CorrectKpiMeasurementCommand(string SubjectType, Guid SubjectId, Guid KpiId, Guid MeasurementId, double Value, string? Note)
    : ICommand, IRequireLinkedEmployee;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class CorrectKpiMeasurementCommandValidator : CustomValidator<CorrectKpiMeasurementCommand>
{
    public CorrectKpiMeasurementCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.KpiId).NotEmpty();
        RuleFor(c => c.MeasurementId).NotEmpty();
        RuleFor(c => c.Note).MaximumLength(KpiMeasurement.NoteMaxLength);
    }
}

/// <summary>Corrects the measurement and saves.</summary>
public sealed class CorrectKpiMeasurementCommandHandler(KpiCommandScope scope) : ICommandHandler<CorrectKpiMeasurementCommand>
{
    private readonly KpiCommandScope _scope = scope;

    public async Task<Result> Handle(CorrectKpiMeasurementCommand command, CancellationToken cancellationToken)
    {
        var kpi = await _scope.KpiForManaging(command.SubjectType, command.SubjectId, command.KpiId, withMeasurements: true, cancellationToken);
        if (kpi.IsFailure)
            return kpi;

        if (kpi.Value.Measurements.All(m => m.Id != command.MeasurementId))
            return Result.Failure(KpiAccessErrors.NotFound);

        var corrected = kpi.Value.CorrectMeasurement(command.MeasurementId, command.Value, command.Note, _scope.EmployeeId, _scope.Actor, _scope.Now);

        return corrected.IsSuccess ? await _scope.SaveTouchingKpi(kpi.Value, cancellationToken) : corrected;
    }
}
