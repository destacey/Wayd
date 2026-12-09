namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>One bar of a throughput forecast's histogram: how many trials finished a given number of work items.</summary>
public sealed record ThroughputHistogramBucketDto
{
    /// <summary>The number of work items finished by the target date.</summary>
    public required int WorkItems { get; init; }

    /// <summary>How many trials finished exactly <c>workItems</c> work items.</summary>
    public required int Trials { get; init; }
}
