using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Creates a business organization beneath a parent from a day, past or future.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Code">Its short code, unique among business organizations.</param>
/// <param name="Description">What it is for.</param>
/// <param name="LevelLabelId">The name for its level, or null for none.</param>
/// <param name="ParentId">The organization it sits beneath.</param>
/// <param name="StartsOn">The first day it is in the tree.</param>
public sealed record CreateBusinessOrganizationCommand(string Name, string Code, string? Description, Guid? LevelLabelId, Guid ParentId, LocalDate StartsOn)
    : ICommand<ObjectIdAndKey>;

public sealed class CreateBusinessOrganizationCommandValidator : CustomValidator<CreateBusinessOrganizationCommand>
{
    public CreateBusinessOrganizationCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(BusinessOrganization.NameMaxLength);
        RuleFor(c => c.Code).ValidBusinessOrganizationCode();
        RuleFor(c => c.Description).MaximumLength(BusinessOrganization.DescriptionMaxLength);
        RuleFor(c => c.ParentId).NotEmpty();
        RuleFor(c => c.StartsOn).NotEmpty();
    }
}

public sealed class CreateBusinessOrganizationCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CreateBusinessOrganizationCommand, ObjectIdAndKey>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result<ObjectIdAndKey>> Handle(CreateBusinessOrganizationCommand request, CancellationToken cancellationToken)
    {
        var created = await _scope.ChangeTree(ownerships: null, async tree =>
        {
            var code = new BusinessOrganizationCode(request.Code);
            if (tree.Organizations.Any(o => o.Code == code))
                return Result.Failure<BusinessOrganization>(BusinessOrganizationErrors.DuplicateCode);

            var label = await _scope.CheckLabelAssignable(request.LevelLabelId, currentLabelId: null, cancellationToken);
            if (label.IsFailure)
                return Result.Failure<BusinessOrganization>(label.Error);

            var organization = BusinessOrganization.Create(
                tree, request.Name, code, request.Description, request.LevelLabelId,
                request.ParentId, request.StartsOn, endsOn: null, _scope.Actor, _scope.Now);
            if (organization.IsSuccess)
                _scope.DbContext.BusinessOrganizations.Add(organization.Value);

            return organization;
        }, cancellationToken);

        return created.Map(o => new ObjectIdAndKey(o.Id, o.Key));
    }
}
