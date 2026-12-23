namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Activates or deactivates a level label. An inactive one is not offered; organizations that have it keep it.
/// </summary>
/// <param name="Id">The label's id.</param>
/// <param name="IsActive">True to activate, false to deactivate.</param>
public sealed record SetBusinessOrganizationLevelLabelActiveCommand(Guid Id, bool IsActive) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class SetBusinessOrganizationLevelLabelActiveCommandValidator : CustomValidator<SetBusinessOrganizationLevelLabelActiveCommand>
{
    public SetBusinessOrganizationLevelLabelActiveCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

/// <summary>Activates or deactivates and saves.</summary>
public sealed class SetBusinessOrganizationLevelLabelActiveCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<SetBusinessOrganizationLevelLabelActiveCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(SetBusinessOrganizationLevelLabelActiveCommand command, CancellationToken cancellationToken)
    {
        var label = await _scope.DbContext.BusinessOrganizationLevelLabels.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (label is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        var changed = command.IsActive
            ? label.Activate(_scope.Actor, _scope.Now)
            : label.Deactivate(_scope.Actor, _scope.Now);

        return changed.IsSuccess ? await _scope.Save(cancellationToken) : changed;
    }
}
