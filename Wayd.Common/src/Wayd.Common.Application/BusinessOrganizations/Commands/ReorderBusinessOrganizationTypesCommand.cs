using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Puts the organization types in a new order.
/// </summary>
/// <param name="TypeIds">Every type, active and inactive, each once, in their new order.</param>
public sealed record ReorderBusinessOrganizationTypesCommand(IReadOnlyList<Guid> TypeIds) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class ReorderBusinessOrganizationTypesCommandValidator : CustomValidator<ReorderBusinessOrganizationTypesCommand>
{
    public ReorderBusinessOrganizationTypesCommandValidator()
    {
        RuleFor(c => c.TypeIds).NotNull();
    }
}

/// <summary>Reorders every type and saves.</summary>
public sealed class ReorderBusinessOrganizationTypesCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<ReorderBusinessOrganizationTypesCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(ReorderBusinessOrganizationTypesCommand command, CancellationToken cancellationToken) =>
        await _scope.ChangeTypeList(
            async () =>
            {
                var types = await _scope.DbContext.BusinessOrganizationTypes.ToListAsync(cancellationToken);
                return BusinessOrganizationType.Reorder(types, command.TypeIds, _scope.Actor, _scope.Now).Map(() => types);
            },
            cancellationToken);
}
