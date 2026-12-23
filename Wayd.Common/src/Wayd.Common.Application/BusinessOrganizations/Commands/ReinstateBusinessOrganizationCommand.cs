namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Takes back a business organization's end, as though it had never ended.</summary>
/// <param name="Id">The organization's id.</param>
public sealed record ReinstateBusinessOrganizationCommand(Guid Id) : ICommand;

public sealed class ReinstateBusinessOrganizationCommandValidator : CustomValidator<ReinstateBusinessOrganizationCommand>
{
    public ReinstateBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

public sealed class ReinstateBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<ReinstateBusinessOrganizationCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(ReinstateBusinessOrganizationCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.Reinstate(tree, _scope.Actor, _scope.Now),
            cancellationToken);
}
