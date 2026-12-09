namespace Wayd.Planning.Application.Risks.Dtos;

/// <summary>A status a risk can have: Open or Closed. Returned by the risk statuses lookup.</summary>
public sealed record RiskStatusDto
{
    /// <summary>The status's numeric value: 1 Open, 2 Closed.</summary>
    public int Id { get; set; }
    /// <summary>The status's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the status means.</summary>
    public string? Description { get; set; }
    /// <summary>The position the status is listed in, lowest first.</summary>
    public int Order { get; set; }
}
