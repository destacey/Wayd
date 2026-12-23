using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Defines a level label, last in the list.
/// </summary>
/// <param name="Name">What the label is called; unique, ignoring case.</param>
/// <param name="Description">What it is for.</param>
public sealed record CreateBusinessOrganizationLevelLabelCommand(string Name, string? Description) : ICommand<Guid>;

/// <summary>Rejects malformed input.</summary>
public sealed class CreateBusinessOrganizationLevelLabelCommandValidator : CustomValidator<CreateBusinessOrganizationLevelLabelCommand>
{
    public CreateBusinessOrganizationLevelLabelCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganizationLevelLabel.NameMaxLength);
        RuleFor(c => c.Description).MaximumLength(BusinessOrganizationLevelLabel.DescriptionMaxLength);
    }
}

/// <summary>Creates the label and saves, returning its id.</summary>
public sealed class CreateBusinessOrganizationLevelLabelCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CreateBusinessOrganizationLevelLabelCommand, Guid>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result<Guid>> Handle(CreateBusinessOrganizationLevelLabelCommand command, CancellationToken cancellationToken) =>
        _scope.ChangeLabelList(() => Create(command, cancellationToken), cancellationToken);

    private async Task<Result<Guid>> Create(CreateBusinessOrganizationLevelLabelCommand command, CancellationToken cancellationToken)
    {
        var name = command.Name.Trim();
        if (await _scope.DbContext.BusinessOrganizationLevelLabels.AnyAsync(c => c.Name == name, cancellationToken))
            return Result.Failure<Guid>(BusinessOrganizationErrors.DuplicateLabelName);

        var last = await _scope.DbContext.BusinessOrganizationLevelLabels.Select(c => (int?)c.Order).MaxAsync(cancellationToken);

        var created = BusinessOrganizationLevelLabel.Create(name, command.Description, (last ?? -1) + 1, _scope.Actor, _scope.Now);
        if (created.IsFailure)
            return Result.Failure<Guid>(created.Error);

        _scope.DbContext.BusinessOrganizationLevelLabels.Add(created.Value);

        return created.Value.Id;
    }
}
