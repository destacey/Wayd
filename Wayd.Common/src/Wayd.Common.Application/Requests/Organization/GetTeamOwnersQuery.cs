using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;

namespace Wayd.Common.Application.Requests.Organization;

/// <summary>
/// Which business organization owned each of the teams on every day from <paramref name="From"/> to
/// <paramref name="To"/> inclusive, or null while the business organizations feature is off.
/// </summary>
/// <remarks>
/// Dated periods rather than one owner, because a team's owner changes when it is given another and when the team
/// moves in the hierarchy. Asks nothing of the caller: everyone who can view a team sees its owner.
/// </remarks>
public sealed record GetTeamOwnersQuery(IReadOnlyCollection<Guid> TeamIds, LocalDate From, LocalDate To) : IQuery<RecordOwners?>;

public sealed class GetTeamOwnersQueryValidator : CustomValidator<GetTeamOwnersQuery>
{
    public GetTeamOwnersQueryValidator()
    {
        RuleFor(q => q.TeamIds)
            .NotNull();

        RuleFor(q => q.To)
            .GreaterThanOrEqualTo(q => q.From);
    }
}
