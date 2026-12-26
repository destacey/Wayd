using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Work.Application.WorkTeams.WorkDistribution;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>
/// Where a team's completed work went from <c>from</c> to <c>to</c>, grouped by one dimension.
/// For a team of teams it covers every team beneath it, each placed by <c>teamRelationships</c>.
/// </summary>
/// <remarks>
/// <see cref="WorkDistributionTeamRowDto.Cells"/> and <see cref="WorkDistributionPeriodDto.Values"/> line up with
/// <see cref="Groups"/> by index.
/// </remarks>
public sealed record TeamWorkDistributionDto
{
    /// <summary>The team or team of teams the report is for.</summary>
    public required WorkTeamNavigationDto Team { get; init; }

    /// <summary>What the work is grouped by.</summary>
    public required WorkDistributionDimension Dimension { get; init; }

    /// <summary>
    /// Whether each team's work is counted where the team was, and under the owner it had, on the day the work was done
    /// (Historical), or all of it where the team is now, under today's owner (Current).
    /// </summary>
    public required TeamRelationships TeamRelationships { get; init; }

    /// <summary>
    /// Current relationships only: the work left out because its team was beneath this one when it was done but is not now.
    /// Null when there is none.
    /// </summary>
    public WorkDistributionLeftOutDto? LeftOut { get; init; }

    /// <summary>The first day of the range.</summary>
    public required LocalDate From { get; init; }

    /// <summary>The last day of the range, included.</summary>
    public required LocalDate To { get; init; }

    /// <summary>
    /// The IANA id of the time zone the range and periods are counted in: that of the team's, or the team of
    /// teams', operating model in effect on <c>to</c>, or the system time zone for one that has none.
    /// </summary>
    public required string TimeZone { get; init; }

    /// <summary>Totals over all the completed work in the range.</summary>
    public required WorkDistributionSummaryDto Summary { get; init; }

    /// <summary>
    /// The groups the work fell into under the chosen dimension: records first, then the No program or No theme
    /// group, then No project; within each, largest <c>value</c> first. A row's <c>cells</c> and a period's
    /// <c>values</c> and <c>shares</c> follow this order by position.
    /// </summary>
    public List<WorkDistributionGroupDto> Groups { get; init; } = [];

    /// <summary>The team hierarchy, pre-ordered from the requested team, each placed under its latest parent in the window, or under its current one by current relationships.</summary>
    public List<WorkDistributionTeamRowDto> Teams { get; init; } = [];

    /// <summary>
    /// The range split into contiguous periods, in date order: weeks for a range up to 31 days, two weeks up to 184
    /// days, otherwise calendar months. The last period is cut short at <c>to</c>.
    /// </summary>
    public List<WorkDistributionPeriodDto> Periods { get; init; } = [];

    /// <summary>
    /// Business organization dimension only: each change of owner inside the range, up to today, among the teams whose work is
    /// counted, in date order, whichever relationships were asked for. A change after the range is not listed, though it changes
    /// what current relationships show.
    /// </summary>
    public List<WorkDistributionOwnerChangeDto> OwnerChanges { get; init; } = [];
}

/// <summary>Work a team of teams' report leaves out because its teams have since moved out from beneath it.</summary>
/// <param name="Items">How many completed work items were left out.</param>
/// <param name="Teams">The teams that did them, by name.</param>
public sealed record WorkDistributionLeftOutDto(int Items, List<WorkDistributionTeamReferenceDto> Teams);

/// <summary>A day in a work distribution report's range on which teams passed from one business organization to another.</summary>
public sealed record WorkDistributionOwnerChangeDto
{
    /// <summary>
    /// The first day in the report under the new owner. Days a team was not active, or by historical relationships was
    /// outside the requested team of teams, are not in the report.
    /// </summary>
    public required LocalDate Date { get; init; }

    /// <summary>The business organization that owned the teams on their last day in the report before it, by its present name.</summary>
    public required BusinessOrganizationReferenceDto From { get; init; }

    /// <summary>The business organization that owned them from that day, by its present name.</summary>
    public required BusinessOrganizationReferenceDto To { get; init; }

    /// <summary>The teams that changed owner, by name. Teams of teams are not listed.</summary>
    public required List<WorkDistributionTeamReferenceDto> Teams { get; init; }
}

/// <summary>Totals over all the completed work in a work distribution report.</summary>
public sealed record WorkDistributionSummaryDto
{
    /// <summary>How many work items the teams in the report completed in the range.</summary>
    public int ItemsCompleted { get; init; }

    /// <summary>Completed items from teams that sized in story points on the day each was done.</summary>
    public int ItemsInPointSizedTeams { get; init; }

    /// <summary>Of <c>itemsInPointSizedTeams</c>, those with story points; 0 is an estimate.</summary>
    public int EstimatedItems { get; init; }

    /// <summary>Estimated story points; filled-in points are reported separately.</summary>
    public double StoryPoints { get; init; }

    /// <summary>Items whose estimate was filled from their team's average, in whatever unit the team sized in.</summary>
    public int FilledItems { get; init; }

    /// <summary>The story points filled in; fills in other units are not story points and are left out.</summary>
    public double FilledStoryPoints { get; init; }

    /// <summary>Teams (not teams of teams) that completed work in the window.</summary>
    public int TeamsIncluded { get; init; }

    /// <summary>Teams whose work the measure leaves out: under story points, teams that size by anything else.</summary>
    public List<WorkDistributionTeamReferenceDto> ExcludedTeams { get; init; } = [];

    /// <summary>Items with no project in their ancestry.</summary>
    public int NoProjectItems { get; init; }

    /// <summary>Percent of the measured total with no project.</summary>
    public double NoProjectShare { get; init; }
}

/// <summary>A team named in a work distribution report.</summary>
/// <param name="Id">The team's id.</param>
/// <param name="Code">The team's code.</param>
/// <param name="Name">The team's name.</param>
public sealed record WorkDistributionTeamReferenceDto(Guid Id, string Code, string Name);

/// <summary>One group a work distribution report splits completed work into, such as a project or a work type.</summary>
public sealed record WorkDistributionGroupDto
{
    /// <summary>Stable within a response; cells and periods refer to groups by position, not by this.</summary>
    public required string Id { get; init; }

    /// <summary>
    /// What the group stands for: Record (a portfolio, program, project, theme, work type or business organization), NoProject (work with
    /// no project), or MissingLevel (work on a project that has no program, or no theme).
    /// </summary>
    public required WorkDistributionGroupKind Kind { get; init; }

    /// <summary>The portfolio, program, project, theme or business organization's id; null for work types and gap groups.</summary>
    public Guid? RecordId { get; init; }

    /// <summary>The portfolio, program, project, theme or business organization's key; null for work types and gap groups.</summary>
    public string? RecordKey { get; init; }

    /// <summary>
    /// For a business organization group: its short code, which tells apart two organizations with one name. Null for any
    /// other group.
    /// </summary>
    public string? RecordCode { get; init; }

    /// <summary>
    /// The group's display name: the record's or work type's name, or No project, No program or No theme for a gap
    /// group.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>For a program or project group: the portfolio it belongs to.</summary>
    public NavigationDto? Portfolio { get; init; }

    /// <summary>For a project group: its program, when it has one.</summary>
    public NavigationDto? Program { get; init; }

    /// <summary>Keys of the projects whose work landed in this group, ordered.</summary>
    public List<string> ProjectKeys { get; init; } = [];

    /// <summary>How many distinct programs the projects in <c>projectKeys</c> belong to.</summary>
    public int ProgramCount { get; init; }

    /// <summary>
    /// How many completed work items the group holds. Fractional when theme work is split evenly across a
    /// project's themes.
    /// </summary>
    public double Items { get; init; }

    /// <summary>The story points of the group's items from teams that sized in story points, not counting filled-in points.</summary>
    public double StoryPoints { get; init; }

    /// <summary>The story points filled in from team averages for the group's unestimated items.</summary>
    public double FilledStoryPoints { get; init; }

    /// <summary>The group's total in the requested measure.</summary>
    public double Value { get; init; }

    /// <summary>Percent of the measured total.</summary>
    public double Share { get; init; }

    /// <summary>Work type groups only: the part of <c>value</c> with no project.</summary>
    public double? NoProjectValue { get; init; }

    /// <summary>Work type groups only: percent of this group's value with no project.</summary>
    public double? NoProjectShare { get; init; }

    /// <summary>The team that completed the most of the group's work, by <c>value</c>; null when no team in the report did.</summary>
    public WorkDistributionContributorDto? LargestContributor { get; init; }
}

/// <summary>A team's contribution to one work distribution group.</summary>
/// <param name="TeamId">The team's id.</param>
/// <param name="Code">The team's code.</param>
/// <param name="Name">The team's name.</param>
/// <param name="Value">The team's part of the group's total, in the requested measure.</param>
/// <param name="Items">How many of the group's completed work items the team did; fractional when theme work is split.</param>
public sealed record WorkDistributionContributorDto(Guid TeamId, string Code, string Name, double Value, double Items);

/// <summary>
/// One team in a work distribution report's team hierarchy, with its work split across the groups. A team of
/// teams' figures include the work of every team beneath it.
/// </summary>
public sealed record WorkDistributionTeamRowDto
{
    /// <summary>The team's id.</summary>
    public required Guid TeamId { get; init; }

    /// <summary>The team's code.</summary>
    public required string Code { get; init; }

    /// <summary>The team's name.</summary>
    public required string Name { get; init; }

    /// <summary>Whether the row is a team of teams rather than a team.</summary>
    public required bool IsTeamOfTeams { get; init; }

    /// <summary>The <c>teamId</c> of the row it sits under; null for the requested team.</summary>
    public Guid? ParentId { get; init; }

    /// <summary>The row's depth in the hierarchy: 0 for the requested team, 1 for the teams directly under it, and so on.</summary>
    public int Level { get; init; }

    /// <summary>True when the row completed work but the measure counts none of it.</summary>
    public bool Excluded { get; init; }

    /// <summary>Why the measure counts none of the row's work; null unless <c>excluded</c>.</summary>
    public string? ExcludedReason { get; init; }

    /// <summary>How many work items the row's team, and any team beneath it, completed in the range.</summary>
    public int Items { get; init; }

    /// <summary>The story points of those items from teams that sized in story points, not counting filled-in points.</summary>
    public double StoryPoints { get; init; }

    /// <summary>The row's total in the requested measure.</summary>
    public double Value { get; init; }

    /// <summary>The row's work in each group, in the order of the report's <c>groups</c>.</summary>
    public List<WorkDistributionCellDto> Cells { get; init; } = [];

    /// <summary>Work type dimension only: percent of this row's value with no project.</summary>
    public double? NoProjectShare { get; init; }
}

/// <param name="Share">Percent of the row's measured total.</param>
public sealed record WorkDistributionCellDto(double Value, double Share, double Items);

/// <summary>One period of a work distribution report, with its work split across the groups.</summary>
public sealed record WorkDistributionPeriodDto
{
    /// <summary>The first day of the period.</summary>
    public required LocalDate Start { get; init; }

    /// <summary>The last day of the period, included.</summary>
    public required LocalDate End { get; init; }

    /// <summary>How many work items were completed in the period.</summary>
    public int Items { get; init; }

    /// <summary>The period's total in the requested measure.</summary>
    public double Value { get; init; }

    /// <summary>The period's total in each group, in the requested measure, in the order of the report's <c>groups</c>.</summary>
    public List<double> Values { get; init; } = [];

    /// <summary>Percent of the period's measured total, per group.</summary>
    public List<double> Shares { get; init; } = [];

    /// <summary>Percent (0 to 100) of the period's measured total with no project.</summary>
    public double NoProjectShare { get; init; }
}
