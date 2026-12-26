namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Activates or deactivates an organization type. An inactive one is not offered; organizations that have it keep it.
/// </summary>
/// <param name="Id">The type's id.</param>
/// <param name="IsActive">True to activate, false to deactivate.</param>
public sealed record SetBusinessOrganizationTypeActiveCommand(Guid Id, bool IsActive) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class SetBusinessOrganizationTypeActiveCommandValidator : CustomValidator<SetBusinessOrganizationTypeActiveCommand>
{
    public SetBusinessOrganizationTypeActiveCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

/// <summary>Activates or deactivates and saves.</summary>
public sealed class SetBusinessOrganizationTypeActiveCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<SetBusinessOrganizationTypeActiveCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(SetBusinessOrganizationTypeActiveCommand command, CancellationToken cancellationToken)
    {
        var type = await _scope.DbContext.BusinessOrganizationTypes.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (type is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        var changed = command.IsActive
            ? type.Activate(_scope.Actor, _scope.Now)
            : type.Deactivate(_scope.Actor, _scope.Now);

        return changed.IsSuccess ? await _scope.Save(cancellationToken) : changed;
    }
}
