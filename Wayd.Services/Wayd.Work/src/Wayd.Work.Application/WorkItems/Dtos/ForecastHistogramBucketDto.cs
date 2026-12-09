namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// One day of a forecast's histogram: how many simulated trials finished on that day. Days on which no trial
/// finished are left out.
/// </summary>
public sealed record ForecastHistogramBucketDto
{
    /// <summary>The calendar day (UTC) the trials finished on.</summary>
    public required LocalDate Date { get; init; }

    /// <summary>How many trials finished on <c>date</c>.</summary>
    public required int Trials { get; init; }
}
