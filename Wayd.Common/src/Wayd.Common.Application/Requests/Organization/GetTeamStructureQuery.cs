using NodaTime;
using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Common.Application.Requests.Organization;

/// <summary>
/// A team and every team beneath it at any point from <paramref name="From"/> to <paramref name="To"/>
/// inclusive, or null when the team does not exist.
/// </summary>
/// <remarks>
/// The hierarchy comes back as dated edges rather than one resolved tree: a team can move between parents
/// inside the window, and a reader placing an event (a completed work item, say) needs the parent on that
/// event's date.
/// </remarks>
public sealed record GetTeamStructureQuery(Guid TeamId, LocalDate From, LocalDate To) : IQuery<TeamStructure?>;

public sealed class GetTeamStructureQueryValidator : CustomValidator<GetTeamStructureQuery>
{
    public GetTeamStructureQueryValidator()
    {
        RuleFor(q => q.TeamId)
            .NotEmpty();

        RuleFor(q => q.To)
            .GreaterThanOrEqualTo(q => q.From);
    }
}

/// <param name="RootId">The team the structure was requested for.</param>
/// <param name="Teams">The root and every team reachable beneath it through memberships overlapping the window.</param>
/// <param name="Memberships">Each membership between those teams that overlaps the window, with its full date range.</param>
/// <param name="SizingPeriods">
/// Each operating model of a <see cref="TeamType.Team"/> in <paramref name="Teams"/> that overlaps the window.
/// Teams of teams have none.
/// </param>
public sealed record TeamStructure(
    Guid RootId,
    IReadOnlyList<TeamStructureTeam> Teams,
    IReadOnlyList<TeamStructureMembership> Memberships,
    IReadOnlyList<TeamSizingPeriod> SizingPeriods);

/// <param name="ActiveFrom">The team's first active day; null when not known, which counts as always.</param>
/// <param name="ActiveTo">The team's last active day, inclusive; null while none is set.</param>
public sealed record TeamStructureTeam(
    Guid Id, int Key, string Code, string Name, TeamType Type, LocalDate? ActiveFrom = null, LocalDate? ActiveTo = null)
{
    /// <summary>Whether the team was active on <paramref name="date"/>, both ends inclusive.</summary>
    public bool IsActiveOn(LocalDate date) => (ActiveFrom is null || ActiveFrom <= date) && (ActiveTo is null || date <= ActiveTo);

    /// <summary>Whether the team was active on any day from <paramref name="from"/> to <paramref name="to"/>, both ends inclusive.</summary>
    public bool IsActiveWithin(LocalDate from, LocalDate to) => (ActiveFrom is null || ActiveFrom <= to) && (ActiveTo is null || from <= ActiveTo);
}

/// <param name="End">Inclusive; null while the membership is open-ended.</param>
public sealed record TeamStructureMembership(Guid ChildId, Guid ParentId, LocalDate Start, LocalDate? End)
{
    public bool IncludesDate(LocalDate date) => Start <= date && (End is null || date <= End);
}

/// <param name="End">Inclusive; null for the current operating model.</param>
/// <param name="SizingMethod">Which of a work item's estimates the team's work is measured in over the period.</param>
public sealed record TeamSizingPeriod(Guid TeamId, LocalDate Start, LocalDate? End, SizingMethod SizingMethod)
{
    public bool IncludesDate(LocalDate date) => Start <= date && (End is null || date <= End);
}
