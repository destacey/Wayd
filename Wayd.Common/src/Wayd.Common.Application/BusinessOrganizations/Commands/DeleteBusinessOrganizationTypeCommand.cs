namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Deletes an organization type no business organization has. One in use is deactivated instead.
/// </summary>
/// <param name="Id">The type's id.</param>
public sealed record DeleteBusinessOrganizationTypeCommand(Guid Id) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class DeleteBusinessOrganizationTypeCommandValidator : CustomValidator<DeleteBusinessOrganizationTypeCommand>
{
    public DeleteBusinessOrganizationTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}

/// <summary>Deletes the type when nothing uses it, and saves.</summary>
public sealed class DeleteBusinessOrganizationTypeCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<DeleteBusinessOrganizationTypeCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(DeleteBusinessOrganizationTypeCommand command, CancellationToken cancellationToken)
    {
        var type = await _scope.DbContext.BusinessOrganizationTypes.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (type is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        if (await _scope.DbContext.BusinessOrganizations.AnyAsync(o => o.TypeId == command.Id, cancellationToken))
            return Result.Failure(BusinessOrganizationErrors.TypeInUse);

        type.Delete(_scope.Actor, _scope.Now);
        _scope.DbContext.BusinessOrganizationTypes.Remove(type);

        return await _scope.Save(cancellationToken);
    }
}
