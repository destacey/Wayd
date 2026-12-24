using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;

/// <summary>
/// Rewrites one of a record's owner periods that was recorded wrongly. Giving it the owner of the period before takes
/// back a change that will not happen.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="PeriodId">The period to rewrite.</param>
/// <param name="OrganizationId">The owner it should have had.</param>
/// <param name="Start">The day it should have started; ignored when it is given the owner of the period before.</param>
public sealed record CorrectRecordOwnerPeriodCommand(string SubjectType, Guid SubjectId, Guid PeriodId, Guid OrganizationId, LocalDate Start) : ICommand;

public sealed class CorrectRecordOwnerPeriodCommandValidator : CustomValidator<CorrectRecordOwnerPeriodCommand>
{
    public CorrectRecordOwnerPeriodCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(OwnershipSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.PeriodId).NotEmpty();
        RuleFor(c => c.OrganizationId).NotEmpty();
        RuleFor(c => c.Start).NotEmpty();
    }
}

public sealed class CorrectRecordOwnerPeriodCommandHandler(RecordOwnershipCommandScope scope) : ICommandHandler<CorrectRecordOwnerPeriodCommand>
{
    private readonly RecordOwnershipCommandScope _scope = scope;

    public Task<Result> Handle(CorrectRecordOwnerPeriodCommand request, CancellationToken cancellationToken) =>
        _scope.Change(request.SubjectType, request.SubjectId, async (tree, subjectType) =>
        {
            var ownership = tree.FindOwnership(subjectType.Descriptor, request.SubjectId);
            var period = ownership?.Periods.FirstOrDefault(p => p.Id == request.PeriodId);
            if (ownership is null || period is null)
                return Result.Failure(RecordOwnership.PeriodNotFound);

            // Only a new start is checked: the record may since have been given a parent on the day the period starts, and
            // its owner before or after that can still be wrong.
            if (request.Start != period.DateRange.Start && !ownership.JoinsPeriodBefore(request.PeriodId, request.OrganizationId))
            {
                var top = await RecordOwnershipCommandScope.CheckHasNoParent(subjectType, request.SubjectId, request.Start, cancellationToken);
                if (top.IsFailure)
                    return top;
            }

            return ownership.CorrectPeriod(tree, request.PeriodId, request.OrganizationId, request.Start, _scope.Actor, _scope.Now);
        }, cancellationToken);
}
