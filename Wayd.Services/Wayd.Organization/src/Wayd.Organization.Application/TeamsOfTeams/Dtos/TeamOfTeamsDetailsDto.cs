using System.ComponentModel.DataAnnotations;
using Mapster;
using Wayd.Organization.Application.Models;
using Wayd.Organization.Application.Teams.Dtos;
using NodaTime;

namespace Wayd.Organization.Application.TeamsOfTeams.Dtos;

/// <summary>A team of teams in full, with the team of teams it belongs to today. Returned when one team of teams is fetched.</summary>
public class TeamOfTeamsDetailsDto : IMapFrom<BaseTeam>
{
    /// <summary>
    /// The team of teams' unique identifier.
    /// </summary>
    [Required]
    public Guid Id { get; set; }

    /// <summary>
    /// The team of teams' numeric key, an alternate to its <c>id</c>. Endpoints differ in which of the two they accept; a uuid parameter takes the id.
    /// </summary>
    [Required]
    public int Key { get; set; }

    /// <summary>
    /// The name of the team of teams.
    /// </summary>
    [Required]
    public required string Name { get; set; }

    /// <summary>
    /// The team of teams' short code, 2 to 10 characters, unique across teams and teams of teams.
    /// </summary>
    [Required]
    public required string Code { get; set; }

    /// <summary>
    /// The team of teams' description, or null when it has none.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The team type's display name: "Team" or "Team of Teams".
    /// </summary>
    [Required]
    public required string Type { get; set; }

    /// <summary>
    /// The date the team of teams became active.
    /// </summary>
    public LocalDate ActiveDate { get; set; }

    /// <summary>
    /// The date the team of teams became inactive, or null while it is active.
    /// </summary>
    public LocalDate? InactiveDate { get; set; }

    /// <summary>
    /// Whether the team of teams is active.
    /// </summary>
    [Required]
    public bool IsActive { get; set; }

    /// <summary>
    /// The team of teams this one belongs to today, or null when it belongs to none.
    /// </summary>
    public TeamNavigationDto? TeamOfTeams { get; set; }

    /// <summary>
    /// The business organization accountable for the team of teams today, set or inherited; null while the business organizations feature is off.
    /// </summary>
    public TeamOwnerDto? Owner { get; set; }

    /// <summary>
    /// Create a TypeAdapterConfig configured to map BaseTeam -> TeamOfTeamsDetailsDto using the provided
    /// asOf date to select the appropriate parent membership. Callers can pass this config to
    /// ProjectToType to perform an EF-friendly projection that uses a captured constant date.
    /// </summary>
    public static TypeAdapterConfig CreateTypeAdapterConfig(LocalDate asOf)
    {
        var cfg = new TypeAdapterConfig();

        cfg.NewConfig<BaseTeam, TeamOfTeamsDetailsDto>()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.Key, src => src.Key)
            .Map(dest => dest.Name, src => src.Name)
            .Map(dest => dest.Code, src => src.Code.Value)
            .Map(dest => dest.Description, src => src.Description)
            .Map(dest => dest.Type, src => src.Type.GetDisplayName())
            .Map(dest => dest.ActiveDate, src => src.ActiveDate)
            .Map(dest => dest.InactiveDate, src => src.InactiveDate)
            .Map(dest => dest.IsActive, src => src.IsActive)
            .Map(dest => dest.TeamOfTeams,
                 src => src.ParentMemberships
                            .Where(m => m.DateRange.Start <= asOf && (m.DateRange.End == null || m.DateRange.End >= asOf))
                            .Select(m => m.Target)
                            .FirstOrDefault());

        return cfg;
    }
}
