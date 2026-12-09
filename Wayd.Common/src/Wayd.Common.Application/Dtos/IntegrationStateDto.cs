using Mapster;
using Wayd.Common.Domain.Models;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// Links an object in an external system to the Wayd record it syncs to, and whether that sync is running.
/// </summary>
public sealed class IntegrationStateDto : IMapFrom<IntegrationState<Guid>>
{
    /// <summary>Id of the Wayd record the external object is linked to, such as a workspace or work process.</summary>
    public required Guid InternalId { get; set; }

    /// <summary>Whether syncing from the external object is active; false while it is paused.</summary>
    public bool IsActive { get; set; }
}
