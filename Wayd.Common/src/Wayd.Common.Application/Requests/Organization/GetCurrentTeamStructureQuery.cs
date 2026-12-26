using NodaTime;

namespace Wayd.Common.Application.Requests.Organization;

/// <summary>
/// A team and every team beneath it by <see cref="TeamRelationships.Current"/> relationships, or null when the team does
/// not exist.
/// </summary>
/// <remarks>
/// Each team has at most one parent, so its membership is given as covering every day: a reader placing past work by
/// date finds today's parent. Closed teams are included however long ago they closed.
/// </remarks>
/// <param name="TeamId">The team at the top.</param>
/// <param name="From">The first day operating models are wanted for.</param>
/// <param name="To">The last day operating models are wanted for.</param>
/// <param name="Today">The day that decides what is current.</param>
public sealed record GetCurrentTeamStructureQuery(Guid TeamId, LocalDate From, LocalDate To, LocalDate Today) : IQuery<TeamStructure?>;

public sealed class GetCurrentTeamStructureQueryValidator : CustomValidator<GetCurrentTeamStructureQuery>
{
    public GetCurrentTeamStructureQueryValidator()
    {
        RuleFor(q => q.TeamId)
            .NotEmpty();

        RuleFor(q => q.To)
            .GreaterThanOrEqualTo(q => q.From);
    }
}
