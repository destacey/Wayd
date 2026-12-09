namespace Wayd.Common.Application.SystemSettings.SprintMetrics.Dtos;

/// <summary>
/// Organization-wide settings for how sprint metrics are averaged. Returned by the get sprint metrics settings
/// endpoint.
/// </summary>
public sealed record SprintMetricsSettingsDto
{
    /// <summary>
    /// How many of a team's most recent completed standard sprints its velocity, predictability and say/do
    /// are averaged over.
    /// </summary>
    public int SprintWindow { get; init; }
}
