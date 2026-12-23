using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>
/// Puts the level labels in a new order.
/// </summary>
/// <param name="LabelIds">Every label, active and inactive, each once, in their new order.</param>
public sealed record ReorderBusinessOrganizationLevelLabelsCommand(IReadOnlyList<Guid> LabelIds) : ICommand;

/// <summary>Rejects malformed input.</summary>
public sealed class ReorderBusinessOrganizationLevelLabelsCommandValidator : CustomValidator<ReorderBusinessOrganizationLevelLabelsCommand>
{
    public ReorderBusinessOrganizationLevelLabelsCommandValidator()
    {
        RuleFor(c => c.LabelIds).NotNull();
    }
}

/// <summary>Reorders every label and saves.</summary>
public sealed class ReorderBusinessOrganizationLevelLabelsCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<ReorderBusinessOrganizationLevelLabelsCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public async Task<Result> Handle(ReorderBusinessOrganizationLevelLabelsCommand command, CancellationToken cancellationToken) =>
        await _scope.ChangeLabelList(
            async () =>
            {
                var labels = await _scope.DbContext.BusinessOrganizationLevelLabels.ToListAsync(cancellationToken);
                return BusinessOrganizationLevelLabel.Reorder(labels, command.LabelIds, _scope.Actor, _scope.Now).Map(() => labels);
            },
            cancellationToken);
}
