namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Deletes a level label no business organization has. One in use is deactivated instead.
/// </summary>
/// <param name="Id">The label's id.</param>
public sealed record DeleteBusinessOrganizationLevelLabelCommand(Guid Id) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class DeleteBusinessOrganizationLevelLabelCommandValidator : CustomValidator<DeleteBusinessOrganizationLevelLabelCommand>
{
    public DeleteBusinessOrganizationLevelLabelCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

/// <summary>Deletes the label when nothing uses it, and saves.</summary>
public sealed class DeleteBusinessOrganizationLevelLabelCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<DeleteBusinessOrganizationLevelLabelCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(DeleteBusinessOrganizationLevelLabelCommand command, CancellationToken cancellationToken)
    {
        var label = await _scope.DbContext.BusinessOrganizationLevelLabels.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (label is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        if (await _scope.DbContext.BusinessOrganizations.AnyAsync(o => o.LevelLabelId == command.Id, cancellationToken))
            return Result.Failure(BusinessOrganizationErrors.LabelInUse);

        label.Delete(_scope.Actor, _scope.Now);
        _scope.DbContext.BusinessOrganizationLevelLabels.Remove(label);

        return await _scope.Save(cancellationToken);
    }
}
