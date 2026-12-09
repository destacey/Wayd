using Wayd.Common.Application.Dtos;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>
/// How many backlog work items a team will finish from <c>forecastStart</c> through
/// <c>targetDate</c>.
/// </summary>
public sealed record TeamThroughputForecastDto
{
    /// <summary>
    /// Whether a forecast could be made: Forecast, or Not Enough History when the team has not
    /// finished enough work recently to forecast from.
    /// </summary>
    public required SimpleNavigationDto Outcome { get; init; }

    /// <summary>The team, and the history its throughput was sampled from.</summary>
    public required ForecastTeamDto Team { get; init; }

    /// <summary>
    /// The first simulated day (UTC).
    /// </summary>
    public required LocalDate ForecastStart { get; init; }

    /// <summary>The last simulated day, included: the date the caller asked about, at most 730 days ahead.</summary>
    public required LocalDate TargetDate { get; init; }

    /// <summary>
    /// Days of history the team's throughput was sampled from.
    /// </summary>
    public int LookbackDays { get; init; }

    /// <summary>
    /// Whether active backlog items were counted ahead of proposed ones.
    /// </summary>
    public bool StartedWorkFirst { get; init; }

    /// <summary>
    /// Simulated days, <c>forecastStart</c> through <c>targetDate</c> inclusive.
    /// </summary>
    public int Days { get; init; }

    /// <summary>
    /// The team's open backlog work items today.
    /// </summary>
    public int BacklogWorkItems { get; init; }

    /// <summary>How many trials were simulated; 0 when no forecast was made.</summary>
    public int Trials { get; init; }

    /// <summary>
    /// How many work items the team finishes at the 50, 70, 85 and 95 percent confidence levels; empty when no
    /// forecast was made.
    /// </summary>
    public List<ThroughputPercentileDto> Percentiles { get; init; } = [];

    /// <summary>How many trials finished each number of work items; empty when no forecast was made.</summary>
    public List<ThroughputHistogramBucketDto> Histogram { get; init; } = [];
}
