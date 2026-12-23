using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Changes a business organization's name, code, description and level label. Its place in the tree stays.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Code">Its short code, unique among business organizations.</param>
/// <param name="Description">What it is for.</param>
/// <param name="LevelLabelId">The name for its level, or null for none.</param>
public sealed record UpdateBusinessOrganizationCommand(Guid Id, string Name, string Code, string? Description, Guid? LevelLabelId) : ICommand;

public sealed class UpdateBusinessOrganizationCommandValidator : CustomValidator<UpdateBusinessOrganizationCommand>
{
    public UpdateBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(c => c.Code).ValidBusinessOrganizationCode();
        RuleFor(c => c.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
    }
}

public sealed class UpdateBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<UpdateBusinessOrganizationCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(UpdateBusinessOrganizationCommand request, CancellationToken cancellationToken)
    {
        var organization = await _scope.DbContext.BusinessOrganizations.FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);
        if (organization is null)
            return Result.Failure(BusinessOrganizationErrors.NotFound);

        var code = new BusinessOrganizationCode(request.Code);
        if (await _scope.DbContext.BusinessOrganizations.AnyAsync(o => o.Id != request.Id && o.Code == code, cancellationToken))
            return Result.Failure(BusinessOrganizationErrors.DuplicateCode);

        var label = await _scope.CheckLabelAssignable(request.LevelLabelId, organization.LevelLabelId, cancellationToken);
        if (label.IsFailure)
            return label;

        var updated = organization.UpdateDetails(request.Name, code, request.Description, request.LevelLabelId, _scope.Actor, _scope.Now);

        return updated.IsSuccess ? await _scope.Save(cancellationToken) : updated;
    }
}
