using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Defines an organization type, last in the list.
/// </summary>
/// <param name="Name">What the type is called; unique, ignoring case.</param>
/// <param name="Description">What it is for.</param>
public sealed record CreateBusinessOrganizationTypeCommand(string Name, string? Description) : ICommand<Guid>;

/// <summary>Rejects malformed input.</summary>
public sealed class CreateBusinessOrganizationTypeCommandValidator : CustomValidator<CreateBusinessOrganizationTypeCommand>
{
    public CreateBusinessOrganizationTypeCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganizationType.NameMaxLength);
        RuleFor(c => c.Description).MaximumLength(BusinessOrganizationType.DescriptionMaxLength);
    }
}

/// <summary>Creates the type and saves, returning its id.</summary>
public sealed class CreateBusinessOrganizationTypeCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CreateBusinessOrganizationTypeCommand, Guid>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result<Guid>> Handle(CreateBusinessOrganizationTypeCommand command, CancellationToken cancellationToken) =>
        _scope.ChangeTypeList(() => Create(command, cancellationToken), cancellationToken);

    private async Task<Result<Guid>> Create(CreateBusinessOrganizationTypeCommand command, CancellationToken cancellationToken)
    {
        var name = command.Name.Trim();
        if (await _scope.DbContext.BusinessOrganizationTypes.AnyAsync(c => c.Name == name, cancellationToken))
            return Result.Failure<Guid>(BusinessOrganizationErrors.DuplicateTypeName);

        var last = await _scope.DbContext.BusinessOrganizationTypes.Select(c => (int?)c.Order).MaxAsync(cancellationToken);

        var created = BusinessOrganizationType.Create(name, command.Description, (last ?? -1) + 1, _scope.Actor, _scope.Now);
        if (created.IsFailure)
            return Result.Failure<Guid>(created.Error);

        _scope.DbContext.BusinessOrganizationTypes.Add(created.Value);

        return created.Value.Id;
    }
}
