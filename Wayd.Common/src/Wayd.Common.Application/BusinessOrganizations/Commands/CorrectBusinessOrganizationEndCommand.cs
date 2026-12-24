namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Rewrites the last day of a business organization that was recorded wrongly.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="LastDay">The day that should have been its last.</param>
/// <param name="SuccessorId">
/// The organization that owns, from the next day, every record this one would have. Null is refused when there is any.
/// </param>
public sealed record CorrectBusinessOrganizationEndCommand(Guid Id, LocalDate LastDay, Guid? SuccessorId = null) : ICommand;

public sealed class CorrectBusinessOrganizationEndCommandValidator : CustomValidator<CorrectBusinessOrganizationEndCommand>
{
    public CorrectBusinessOrganizationEndCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.LastDay).NotEmpty();
        RuleFor(c => c.SuccessorId).NotEqual(Guid.Empty);
    }
}

public sealed class CorrectBusinessOrganizationEndCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CorrectBusinessOrganizationEndCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(CorrectBusinessOrganizationEndCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.CorrectEnd(tree, request.LastDay, request.SuccessorId, _scope.Actor, _scope.Now),
            cancellationToken);
}
