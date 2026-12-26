using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Changes an organization type's name and description.
/// </summary>
/// <param name="Id">The type's id.</param>
/// <param name="Name">What the type is called; unique, ignoring case.</param>
/// <param name="Description">What it is for.</param>
public sealed record UpdateBusinessOrganizationTypeCommand(Guid Id, string Name, string? Description) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class UpdateBusinessOrganizationTypeCommandValidator : CustomValidator<UpdateBusinessOrganizationTypeCommand>
{
    public UpdateBusinessOrganizationTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganizationType.NameMaxLength);
        RuleFor(c => c.Description).MaximumLength(BusinessOrganizationType.DescriptionMaxLength);
    }
}

/// <summary>Changes the type and saves.</summary>
public sealed class UpdateBusinessOrganizationTypeCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<UpdateBusinessOrganizationTypeCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(UpdateBusinessOrganizationTypeCommand command, CancellationToken cancellationToken)
    {
        var type = await _scope.DbContext.BusinessOrganizationTypes.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (type is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        var name = command.Name.Trim();
        if (await _scope.DbContext.BusinessOrganizationTypes.AnyAsync(c => c.Id != command.Id && c.Name == name, cancellationToken))
            return Result.Failure(BusinessOrganizationErrors.DuplicateTypeName);

        var updated = type.UpdateDetails(name, command.Description, _scope.Actor, _scope.Now);

        return updated.IsSuccess ? await _scope.Save(cancellationToken) : updated;
    }
}
