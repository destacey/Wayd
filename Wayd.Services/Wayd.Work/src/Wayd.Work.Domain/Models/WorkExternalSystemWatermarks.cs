using Wayd.Common.Domain.Replication;
using NodaTime;

namespace Wayd.Work.Domain.Models;

/// <summary>
/// When each group of a <see cref="WorkExternalSystem"/>'s fields last took a change (see <see cref="ReplicaWatermark"/>).
/// </summary>
/// <param name="Details">The name and link templates.</param>
public sealed record WorkExternalSystemWatermarks(Instant? Details)
{
    public static WorkExternalSystemWatermarks None { get; } = new((Instant?)null);

    public static WorkExternalSystemWatermarks At(Instant timestamp) => new(timestamp);

    /// <summary>Whether any group took a change later than <paramref name="instant"/>.</summary>
    public bool AnyAfter(Instant instant) => Details > instant;
}
