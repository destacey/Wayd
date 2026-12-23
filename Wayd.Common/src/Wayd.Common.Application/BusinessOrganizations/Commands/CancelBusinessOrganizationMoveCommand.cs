namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Takes back a move, planned or past, so the parent before it runs on.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="PeriodId">The period the move opened.</param>
public sealed record CancelBusinessOrganizationMoveCommand(Guid Id, Guid PeriodId) : ICommand;

public sealed class CancelBusinessOrganizationMoveCommandValidator : CustomValidator<CancelBusinessOrganizationMoveCommand>
{
    public CancelBusinessOrganizationMoveCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.PeriodId).NotEmpty();
    }
}

public sealed class CancelBusinessOrganizationMoveCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CancelBusinessOrganizationMoveCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(CancelBusinessOrganizationMoveCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.CancelMove(tree, request.PeriodId, _scope.Actor, _scope.Now),
            cancellationToken);
}
