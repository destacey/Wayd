namespace Wayd.AppIntegration.Application.Connectors.Dtos;

/// <summary>A kind of outside system Wayd can connect to, returned by the list-connectors operation.</summary>
public sealed class ConnectorListDto
{
    /// <summary>The connector's numeric code.</summary>
    public int Id { get; set; }

    /// <summary>The connector's display name.</summary>
    public required string Name { get; set; }

    /// <summary>What the connector connects to; null when it has no description.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The capabilities this connector supports, each with its display category. Multi-surface
    /// connectors can support more than one capability while still using one connection.
    /// </summary>
    public required IReadOnlyList<ConnectorCapabilityDto> Capabilities { get; set; }
}
