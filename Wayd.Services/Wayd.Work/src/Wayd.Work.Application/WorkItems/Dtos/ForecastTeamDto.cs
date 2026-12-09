using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// A team whose throughput a forecast drew on, and the history it was sampled from: whole UTC
/// days, inclusive.
/// </summary>
public sealed record ForecastTeamDto
{
    /// <summary>The team whose throughput was sampled.</summary>
    public required WorkTeamNavigationDto Team { get; init; }

    /// <summary>The first day of the sampled history.</summary>
    public required LocalDate From { get; init; }

    /// <summary>The last day of the sampled history: the day before the forecast was made.</summary>
    public required LocalDate To { get; init; }

    /// <summary>How many work items the team completed between <c>from</c> and <c>to</c>.</summary>
    public required int ItemsCompleted { get; init; }
}
