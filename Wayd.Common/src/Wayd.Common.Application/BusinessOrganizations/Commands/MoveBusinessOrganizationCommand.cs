namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Moves a business organization beneath another parent from a day, past or future.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="ParentId">The new parent.</param>
/// <param name="EffectiveOn">The first day beneath the new parent.</param>
public sealed record MoveBusinessOrganizationCommand(Guid Id, Guid ParentId, LocalDate EffectiveOn) : ICommand;

public sealed class MoveBusinessOrganizationCommandValidator : CustomValidator<MoveBusinessOrganizationCommand>
{
    public MoveBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.ParentId).NotEmpty();
        RuleFor(c => c.EffectiveOn).NotEmpty();
    }
}

public sealed class MoveBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<MoveBusinessOrganizationCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(MoveBusinessOrganizationCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.Move(tree, request.ParentId, request.EffectiveOn, _scope.Actor, _scope.Now),
            cancellationToken);
}
