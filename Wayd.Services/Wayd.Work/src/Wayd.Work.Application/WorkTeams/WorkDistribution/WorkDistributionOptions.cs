using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Work.Application.WorkTeams.WorkDistribution;

/// <summary>What completed work is grouped by.</summary>
public enum WorkDistributionDimension
{
    /// <summary>By the portfolio of the project each item counts toward.</summary>
    Portfolio = 0,

    /// <summary>By the program of the project each item counts toward; a project with no program falls in No program.</summary>
    Program = 1,

    /// <summary>By the project each item counts toward.</summary>
    Project = 2,

    /// <summary>By the strategic themes of the project each item counts toward; a project with no theme falls in No theme.</summary>
    StrategicTheme = 3,

    /// <summary>By each item's work type.</summary>
    WorkType = 4,

    /// <summary>
    /// By the business organization that owns the team that did the work. Every team has an owner: one nobody set an owner
    /// for belongs to the top of the business organization tree.
    /// </summary>
    BusinessOrganization = 5,
}

/// <summary>How each completed work item is weighed.</summary>
public enum WorkDistributionMeasure
{
    /// <summary>Every item counts as one, in every team, as a team that sizes by count does.</summary>
    Count = 0,

    /// <summary>Story points, only from teams that sized in story points on the day the work was done.</summary>
    StoryPoints = 1,

    /// <summary>
    /// Each team's split measured in its own sizing method (story points, effort, size or count, as it sized
    /// on the day the work was done), then combined by share of completed items, so estimates are never added
    /// across teams whose scales differ or across one team's units.
    /// </summary>
    TeamEffort = 2,
}

/// <summary>What an estimate-based measure does with a work item that has no estimate in its team's unit.</summary>
public enum UnestimatedHandling
{
    /// <summary>The item adds nothing to the measure.</summary>
    Exclude = 0,

    /// <summary>The average estimate per estimated item of the same team, sizing method and work type in the window.</summary>
    TeamAverage = 1,
}

/// <summary>How work on a project with several effective themes is credited.</summary>
public enum ThemeCounting
{
    /// <summary>Divided evenly, so the dimension adds up to 100% like the others.</summary>
    SplitEvenly = 0,

    /// <summary>Counted in full under each theme; shares then add up to more than 100%.</summary>
    CountFully = 1,
}

/// <summary>What a work distribution group stands for.</summary>
public enum WorkDistributionGroupKind
{
    /// <summary>A portfolio, program, project, strategic theme, work type or business organization.</summary>
    Record = 0,

    /// <summary>Neither the work item nor its parents link to a project.</summary>
    NoProject = 1,

    /// <summary>The work is on a project, but the project has no program or no theme.</summary>
    MissingLevel = 2,
}

/// <param name="TeamRelationships">Which teams' work a team of teams' report counts, where each team is placed, and whose owner its work is put under.</param>
public sealed record WorkDistributionOptions(
    WorkDistributionDimension Dimension,
    WorkDistributionMeasure Measure,
    UnestimatedHandling Unestimated,
    ThemeCounting ThemeCounting,
    TeamRelationships TeamRelationships = TeamRelationships.Historical);
