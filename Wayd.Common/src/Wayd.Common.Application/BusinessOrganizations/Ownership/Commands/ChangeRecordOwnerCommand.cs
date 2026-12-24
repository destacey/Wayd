using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;

/// <summary>
/// Sets the business organization that owns a record from a day, past or future. The owner it had until then stays in its
/// history. Refused when the record has a parent on that day.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="OrganizationId">The new owner.</param>
/// <param name="EffectiveOn">The first day it is the owner.</param>
/// <param name="LastDay">
/// The last day it is the owner, after which the owner it replaced is again, as for an organization that has ended. Null
/// when it stays the owner until the next change.
/// </param>
public sealed record ChangeRecordOwnerCommand(
    string SubjectType, Guid SubjectId, Guid OrganizationId, LocalDate EffectiveOn, LocalDate? LastDay = null) : ICommand;

public sealed class ChangeRecordOwnerCommandValidator : CustomValidator<ChangeRecordOwnerCommand>
{
    public ChangeRecordOwnerCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(OwnershipSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.OrganizationId).NotEmpty();
        RuleFor(c => c.EffectiveOn).NotEmpty();
        RuleFor(c => c.LastDay).GreaterThanOrEqualTo(c => c.EffectiveOn).LessThan(LocalDate.MaxIsoValue);
    }
}

public sealed class ChangeRecordOwnerCommandHandler(RecordOwnershipCommandScope scope) : ICommandHandler<ChangeRecordOwnerCommand>
{
    private readonly RecordOwnershipCommandScope _scope = scope;

    public Task<Result> Handle(ChangeRecordOwnerCommand request, CancellationToken cancellationToken) =>
        _scope.Change(request.SubjectType, request.SubjectId, async (tree, subjectType) =>
        {
            var top = await RecordOwnershipCommandScope.CheckHasNoParent(subjectType, request.SubjectId, request.EffectiveOn, cancellationToken);
            if (top.IsFailure)
                return top;

            if (tree.FindOwnership(subjectType.Descriptor, request.SubjectId) is { } ownership)
                return ownership.ChangeOwner(tree, request.OrganizationId, request.EffectiveOn, request.LastDay, _scope.Actor, _scope.Now);

            return RecordOwnership
                .Create(tree, subjectType.Descriptor, request.SubjectId, request.OrganizationId, request.EffectiveOn, request.LastDay, _scope.Actor, _scope.Now)
                .Tap(_scope.Add);
        }, cancellationToken);
}
