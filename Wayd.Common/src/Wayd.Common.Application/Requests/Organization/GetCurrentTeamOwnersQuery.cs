using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Dtos;

namespace Wayd.Common.Application.Requests.Organization;

/// <summary>
/// The business organization that owns each of the teams by <see cref="TeamRelationships.Current"/> relationships, or null
/// while the business organizations feature is off.
/// </summary>
/// <remarks>
/// Differs from the owner a closed team's own page names: a closed team is in no team of teams any more, so it inherits
/// nothing there, while here it has the owner of the last one it was in. Asks nothing of the caller: everyone who can
/// view a team sees its owner.
/// </remarks>
/// <param name="TeamIds">The teams.</param>
/// <param name="Today">The day that decides what is current.</param>
public sealed record GetCurrentTeamOwnersQuery(IReadOnlyCollection<Guid> TeamIds, LocalDate Today) : IQuery<CurrentTeamOwners?>;

/// <param name="ByTeam">The owner of every team asked about, by the team's id.</param>
public sealed record CurrentTeamOwners(IReadOnlyDictionary<Guid, BusinessOrganizationReferenceDto> ByTeam);

public sealed class GetCurrentTeamOwnersQueryValidator : CustomValidator<GetCurrentTeamOwnersQuery>
{
    public GetCurrentTeamOwnersQueryValidator()
    {
        RuleFor(q => q.TeamIds)
            .NotNull();
    }
}
