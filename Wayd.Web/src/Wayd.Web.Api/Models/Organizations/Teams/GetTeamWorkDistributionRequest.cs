using Wayd.Common.Application.Models.Organizations;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Web.Api.Extensions;
using Wayd.Work.Application.WorkTeams.Queries;
using Wayd.Work.Application.WorkTeams.WorkDistribution;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>
/// A work distribution report for a team or a team of teams. Only the dates are required.
/// </summary>
public sealed record GetTeamWorkDistributionRequest
{
    /// <summary>The first day of completed work to include (yyyy-MM-dd, in the team's time zone).</summary>
    public string? From { get; set; }

    /// <summary>The last day of completed work to include (yyyy-MM-dd, in the team's time zone).</summary>
    public string? To { get; set; }

    /// <summary>What to group work by (default Portfolio).</summary>
    public WorkDistributionDimension? Dimension { get; set; }

    /// <summary>How to weigh each work item (default Count).</summary>
    public WorkDistributionMeasure? Measure { get; set; }

    /// <summary>StoryPoints and TeamEffort: what to do with items that have no estimate in their team's sizing method (default Exclude).</summary>
    public UnestimatedHandling? Unestimated { get; set; }

    /// <summary>Strategic theme only: how to credit a project with several themes (default SplitEvenly).</summary>
    public ThemeCounting? ThemeCounting { get; set; }

    /// <summary>
    /// Count each team's work where the team was, and under the owner it had, on the day the work was done (Historical, the
    /// default), or all of it where the team is now and under today's owner (Current). A closed team stays in the last team
    /// of teams it was in.
    /// </summary>
    public TeamRelationships? TeamRelationships { get; set; }

    /// <returns>False, with <paramref name="error"/> set, when a date is missing or malformed.</returns>
    public bool TryToQuery(TeamIdOrCode teamIdOrCode, out GetTeamWorkDistributionQuery? query, out string? error)
    {
        query = null;
        error = null;

        if (!IsoDateQuery.TryParse(From, out var from) || !IsoDateQuery.TryParse(To, out var to))
        {
            error = IsoDateQuery.FormatError;
            return false;
        }

        if (from is null || to is null)
        {
            error = "Both from and to dates are required.";
            return false;
        }

        query = new GetTeamWorkDistributionQuery(
            teamIdOrCode,
            from.Value,
            to.Value,
            new WorkDistributionOptions(
                Dimension ?? WorkDistributionDimension.Portfolio,
                Measure ?? WorkDistributionMeasure.Count,
                Unestimated ?? UnestimatedHandling.Exclude,
                ThemeCounting ?? Wayd.Work.Application.WorkTeams.WorkDistribution.ThemeCounting.SplitEvenly,
                TeamRelationships ?? Wayd.Common.Application.Requests.Organization.TeamRelationships.Historical));
        return true;
    }
}
