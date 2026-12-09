namespace Wayd.Organization.Application.TeamTypes.Dtos;

/// <summary>A kind of team: a team, or a team of teams. Returned by the team types lookup.</summary>
public sealed record TeamTypeDto
{
    /// <summary>The team type's numeric value: 0 for Team, 1 for Team of Teams.</summary>
    public int Id { get; set; }
    /// <summary>The team type's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the team type is.</summary>
    public string? Description { get; set; }
    /// <summary>The position the type is listed in, lowest first.</summary>
    public int Order { get; set; }
}
