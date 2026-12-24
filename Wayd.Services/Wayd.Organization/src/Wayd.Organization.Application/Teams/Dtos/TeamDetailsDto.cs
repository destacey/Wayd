using System.ComponentModel.DataAnnotations;
using Mapster;
using Wayd.Organization.Application.Models;
using NodaTime;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>A team in full, with the team of teams it belongs to and its operating model today. Returned when one team is fetched.</summary>
public sealed record TeamDetailsDto : IMapFrom<Team>
{
    /// <summary>
    /// The team's unique identifier.
    /// </summary>
    [Required]
    public Guid Id { get; set; }

    /// <summary>
    /// The team's numeric key, an alternate to its <c>id</c>. Endpoints differ in which of the two they accept; a uuid parameter takes the id.
    /// </summary>
    [Required]
    public int Key { get; set; }

    /// <summary>
    /// The name of the team.
    /// </summary>
    [Required]
    public required string Name { get; set; }

    /// <summary>
    /// The team's short code, 2 to 10 characters, unique across teams and teams of teams.
    /// </summary>
    [Required]
    public required string Code { get; set; }

    /// <summary>
    /// The team's description, or null when it has none.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The team type's display name: "Team" or "Team of Teams".
    /// </summary>
    [Required]
    public required string Type { get; set; }

    /// <summary>
    /// The date the team became active.
    /// </summary>
    public LocalDate ActiveDate { get; set; }

    /// <summary>
    /// The date the team became inactive, or null while it is active.
    /// </summary>
    public LocalDate? InactiveDate { get; set; }

    /// <summary>
    /// Whether the team is active.
    /// </summary>
    [Required]
    public bool IsActive { get; set; }

    /// <summary>
    /// The team of teams the team belongs to today, or null when it belongs to none.
    /// </summary>
    public TeamNavigationDto? TeamOfTeams { get; set; }

    /// <summary>
    /// The business organization accountable for the team today, set or inherited; null while the business organizations feature is off.
    /// </summary>
    public TeamOwnerDto? Owner { get; set; }

    /// <summary>
    /// The current operating model of the team.
    /// </summary>
    [Required]
    public required TeamOperatingModelListDto OperatingModel { get; set; }

    /// <summary>
    /// Create a TypeAdapterConfig configured to map BaseTeam -> TeamDetailsDto using the provided
    /// asOf date to select the appropriate parent membership. Callers can pass this config to
    /// ProjectToType to perform an EF-friendly projection that uses a captured constant date.
    /// </summary>
    public static TypeAdapterConfig CreateTypeAdapterConfig(LocalDate asOf)
    {
        var cfg = new TypeAdapterConfig();

        new TeamOperatingModelListDto().ConfigureMapping(cfg);

        cfg.NewConfig<Team, TeamDetailsDto>()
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
                            .FirstOrDefault())
            .Map(dest => dest.OperatingModel, src => src.OperatingModels
                .Where(om => om.DateRange.Start <= asOf && (om.DateRange.End == null || om.DateRange.End >= asOf))
                .First());

        return cfg;
    }
}
