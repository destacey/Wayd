namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Ends a business organization after a day, past or future. It keeps its history.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="LastDay">The last day it is in the tree.</param>
/// <param name="SuccessorId">
/// The organization that owns, from the next day, every record this one would have. Null is refused when there is any.
/// </param>
public sealed record EndBusinessOrganizationCommand(Guid Id, LocalDate LastDay, Guid? SuccessorId = null) : ICommand;

public sealed class EndBusinessOrganizationCommandValidator : CustomValidator<EndBusinessOrganizationCommand>
{
    public EndBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.LastDay).NotEmpty();
        RuleFor(c => c.SuccessorId).NotEqual(Guid.Empty);
    }
}

public sealed class EndBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<EndBusinessOrganizationCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(EndBusinessOrganizationCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.End(tree, request.LastDay, request.SuccessorId, _scope.Actor, _scope.Now),
            cancellationToken);
}
