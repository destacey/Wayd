namespace Wayd.Common.Application.BusinessOrganizations.Commands;

/// <summary>Rewrites a parent period that was recorded wrongly, moving the end of the one before it to match.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="PeriodId">The period to rewrite.</param>
/// <param name="ParentId">The parent it should have had.</param>
/// <param name="Start">The day it should have started.</param>
public sealed record CorrectBusinessOrganizationParentPeriodCommand(Guid Id, Guid PeriodId, Guid ParentId, LocalDate Start) : ICommand;

public sealed class CorrectBusinessOrganizationParentPeriodCommandValidator : CustomValidator<CorrectBusinessOrganizationParentPeriodCommand>
{
    public CorrectBusinessOrganizationParentPeriodCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.PeriodId).NotEmpty();
        RuleFor(c => c.ParentId).NotEmpty();
        RuleFor(c => c.Start).NotEmpty();
    }
}

public sealed class CorrectBusinessOrganizationParentPeriodCommandHandler(BusinessOrganizationCommandScope scope) : ICommandHandler<CorrectBusinessOrganizationParentPeriodCommand>
{
    private readonly BusinessOrganizationCommandScope _scope = scope;

    public Task<Result> Handle(CorrectBusinessOrganizationParentPeriodCommand request, CancellationToken cancellationToken) =>
        _scope.ChangeOrganization(
            request.Id,
            (organization, tree) => organization.CorrectParentPeriod(tree, request.PeriodId, request.ParentId, request.Start, _scope.Actor, _scope.Now),
            cancellationToken);
}
