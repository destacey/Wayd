using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Changes a level label's name and description.
/// </summary>
/// <param name="Id">The label's id.</param>
/// <param name="Name">What the label is called; unique, ignoring case.</param>
/// <param name="Description">What it is for.</param>
public sealed record UpdateBusinessOrganizationLevelLabelCommand(Guid Id, string Name, string? Description) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class UpdateBusinessOrganizationLevelLabelCommandValidator : CustomValidator<UpdateBusinessOrganizationLevelLabelCommand>
{
    public UpdateBusinessOrganizationLevelLabelCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganizationLevelLabel.NameMaxLength);
        RuleFor(c => c.Description).MaximumLength(BusinessOrganizationLevelLabel.DescriptionMaxLength);
    }
}

/// <summary>Changes the label and saves.</summary>
public sealed class UpdateBusinessOrganizationLevelLabelCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<UpdateBusinessOrganizationLevelLabelCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(UpdateBusinessOrganizationLevelLabelCommand command, CancellationToken cancellationToken)
    {
        var label = await _scope.DbContext.BusinessOrganizationLevelLabels.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (label is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        var name = command.Name.Trim();
        if (await _scope.DbContext.BusinessOrganizationLevelLabels.AnyAsync(c => c.Id != command.Id && c.Name == name, cancellationToken))
            return Result.Failure(BusinessOrganizationErrors.DuplicateLabelName);

        var updated = label.UpdateDetails(name, command.Description, _scope.Actor, _scope.Now);

        return updated.IsSuccess ? await _scope.Save(cancellationToken) : updated;
    }
}
