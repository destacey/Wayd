namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Deletes a business organization nothing has ever referred to. Any other is ended instead.</summary>
/// <param name="Id">The organization's id.</param>
public sealed record DeleteBusinessOrganizationCommand(Guid Id) : ICommand;

public sealed class DeleteBusinessOrganizationCommandValidator : CustomValidator<DeleteBusinessOrganizationCommand>
{
    public DeleteBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

public sealed class DeleteBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<DeleteBusinessOrganizationCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(DeleteBusinessOrganizationCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.Delete(tree, _scope.Actor, _scope.Now)
                .Tap(() => _scope.DbContext.BusinessOrganizations.Remove(organization)),
            cancellationToken);
}
