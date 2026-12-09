namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// The day by which a given share of a forecast's trials finished. A forecast reports the 50, 70, 85 and 95
/// percent levels.
/// </summary>
public sealed record ForecastPercentileDto
{
    /// <summary>
    /// The share of trials, as a whole percent, that finished on or before <c>date</c>.
    /// </summary>
    public required int Confidence { get; init; }

    /// <summary>
    /// Null when that many trials did not finish within the forecast horizon.
    /// </summary>
    public LocalDate? Date { get; init; }
}
