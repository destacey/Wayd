namespace Wayd.Common.Application.BackgroundJobs;

/// <summary>
/// A kind of background job that can be run on demand, and possibly scheduled as a recurring job. Returned by the job
/// types endpoint.
/// </summary>
public sealed record BackgroundJobTypeDto
{
    /// <summary>Numeric code of the job type, passed back when running or scheduling a job of this type.</summary>
    public int Id { get; set; }

    /// <summary>Display name of the job type.</summary>
    public required string Name { get; set; }

    /// <summary>What a job of this type does; null when none is defined.</summary>
    public string? Description { get; set; }

    /// <summary>Position of the job type within its group, for sorting.</summary>
    public int Order { get; set; }

    /// <summary>Name of the group the job type is listed under, or Other when it has none.</summary>
    public required string GroupName { get; set; }

    /// <summary>
    /// Whether this type can be registered as a recurring job. Every type can be run on demand
    /// regardless of this value.
    /// </summary>
    public bool IsSchedulable { get; set; }
}
